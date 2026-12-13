#!/bin/bash
#
# End-to-end smoke test for a built ModbusTLSEnergyMeterCLI assembly:
#   1. Starts the meter in a temporary directory (fresh PKI, accounts, log book).
#   2. Checks the embedded web interface ("/"), 401 guards on "/api/v1/status"
#      and "/api/v1/clock", Modbus/TLS read as ReadOnlySunSpec, Modbus/TLS
#      refusal for NO-ROLE, and the SSH server banner.
#   3. Stops the meter and checks "--verify-log" against the log book it wrote.
#   4. Checks "--systemd-unit" and "--systemd-socket" output.
#
# Usage: scripts/smoke-test.sh [path-to-cli-dll]
#

set -u

dll="${1:-ModbusTLSEnergyMeterCLI/bin/Release/net11.0/cloud.charging.open.EnergyMeters.ModbusTLS.CLI.dll}"

if [ ! -f "$dll" ]; then
    echo "CLI assembly not found: $dll" >&2
    exit 1
fi

tmp="$(mktemp -d)"
cleanup() {
    if [ -n "${pid:-}" ]; then
        kill "$pid" 2>/dev/null || true
        wait "$pid" 2>/dev/null || true
    fi
    rm -rf "$tmp"
}
trap cleanup EXIT

dotnet "$dll" \
    --port       18802 \
    --http-port  18351 \
    --ssh-port   22802 \
    --pki        "$tmp/pki" \
    --data       "$tmp/data" \
    --config     "$tmp/configuration.json" \
    > "$tmp/console.log" 2>&1 &
pid=$!

# curl -w writes "000" itself when it could not connect, so nothing
# may be appended on failure ("000000" is not "000"), and "|| true"
# keeps curl's exit 7 from ending the shell before it has waited.
# The ${:-000} is for the case where there is no curl.
root=000
for _ in $(seq 1 60); do
    root="$(curl -sS -o "$tmp/index.html" -w '%{http_code}' http://127.0.0.1:18351/ 2>/dev/null || true)"
    root="${root:-000}"
    if [ "$root" != 000 ]; then
        break
    fi
    # Gone rather than slow: stop waiting for it.
    kill -0 "$pid" 2>/dev/null || break
    sleep 1
done

status="$(curl -sS -o /dev/null -w '%{http_code}' http://127.0.0.1:18351/api/v1/status 2>/dev/null || true)"
status="${status:-000}"

clock="$(curl -sS -o /dev/null -w '%{http_code}' http://127.0.0.1:18351/api/v1/clock 2>/dev/null || true)"
clock="${clock:-000}"

# Modbus/TLS, from a second process as a client.
if dotnet "$dll" --selftest --port 18802 --pki "$tmp/pki" > "$tmp/selftest.log" 2>&1; then
    selftest=0
else
    selftest=$?
fi

# Exit 0 here means the meter said no, as it must.
if dotnet "$dll" --selftest NO-ROLE --port 18802 --pki "$tmp/pki" > "$tmp/selftest-no-role.log" 2>&1; then
    refused=0
else
    refused=$?
fi

# SSH, asked while the meter runs. Its port is given, not left to the
# default of the web port plus 20000: 38351 lies in the range Linux
# hands out to outgoing connections (32768-60999). 22802 lies below it,
# and below Windows' (49152-65535).
ssh_banner="$(timeout 5 bash -c 'exec 3<>/dev/tcp/127.0.0.1/22802 && head -n 1 <&3' 2>/dev/null | tr -d '\r' || true)"

# Asked before it is stopped, so that the answer below means something.
running=0
kill -0 "$pid" 2>/dev/null && running=1

kill "$pid" 2>/dev/null || true
wait "$pid" 2>/dev/null || true
pid=""

# Verify the metrological log book that the meter just wrote on disk.
if dotnet "$dll" --verify-log "$tmp/data/logs" > "$tmp/verify-log.log" 2>&1; then
    verify_log=0
else
    verify_log=$?
fi

# Verify systemd unit and socket generation.
if dotnet "$dll" --systemd-unit --any --port 802 > "$tmp/service.unit" 2>&1; then
    systemd_unit=0
else
    systemd_unit=$?
fi

if dotnet "$dll" --systemd-socket --any --port 802 --config "$tmp/configuration.json" > "$tmp/socket.unit" 2>&1; then
    systemd_socket=0
else
    systemd_socket=$?
fi

echo "GET /                           -> $root"
echo "GET /api/v1/status              -> $status"
echo "GET /api/v1/clock               -> $clock"
echo "Modbus/TLS as ReadOnlySunSpec   -> selftest exit $selftest"
echo "Modbus/TLS as NO-ROLE           -> selftest exit $refused, 0 meaning refused"
echo "SSH 22802                       -> ${ssh_banner:-nothing}"
echo "Log book (--verify-log)         -> exit $verify_log"
echo "systemd (--systemd-unit)        -> exit $systemd_unit"
echo "systemd (--systemd-socket)      -> exit $systemd_socket"

# What the banner says this was built from - in every run, not only a
# red one, because a stamp that reads "unknown" or "-dirty" is worth
# seeing while everything else is green.
awk '/^  built from/ { f = 1 } f && !/^  built from/ && !/^                 / { f = 0 } f' "$tmp/console.log" || true

fault=0
if [ "$root" != 200 ]; then
    echo "The web interface did not answer."
    fault=1
elif ! grep -q "<title>Energy Meter</title>" "$tmp/index.html"; then
    echo "Something answered, but it is not the embedded web interface."
    fault=1
fi
if [ "$status" != 401 ]; then
    echo "The JSON API answered $status where 401 was expected: it is supposed to be shut to anyone not signed in."
    fault=1
fi
if [ "$clock" != 401 ]; then
    echo "The clock answered $clock where 401 was expected: a 404 means the route has gone missing, a 200 that it is open to anyone."
    fault=1
fi
if [ "$selftest" != 0 ]; then
    echo "Read over Modbus/TLS with the ReadOnlySunSpec certificate, it did not answer as it should. What the selftest said:"
    cat "$tmp/selftest.log" || true
    fault=1
fi
if [ "$refused" != 0 ]; then
    echo "Asked over Modbus/TLS with the certificate that carries no role, it did not refuse as it must. What the selftest said:"
    cat "$tmp/selftest-no-role.log" || true
    fault=1
fi
case "$ssh_banner" in
    SSH-2.0-*) ;;
    *) echo "The SSH server did not answer on 22802."; fault=1 ;;
esac
if [ "$verify_log" != 0 ]; then
    echo "--verify-log failed on the log book written during this run:"
    cat "$tmp/verify-log.log" || true
    fault=1
fi
if [ "$systemd_unit" != 0 ] || ! grep -q "Type=notify" "$tmp/service.unit" || ! grep -q "CAP_NET_BIND_SERVICE" "$tmp/service.unit"; then
    echo "--systemd-unit did not emit the expected service unit:"
    cat "$tmp/service.unit" || true
    fault=1
fi
if [ "$systemd_socket" != 0 ] || ! grep -q "ListenStream=802" "$tmp/socket.unit"; then
    echo "--systemd-socket did not emit the expected socket unit:"
    cat "$tmp/socket.unit" || true
    fault=1
fi

if [ "$fault" != 0 ]; then
    echo
    if [ "$running" = 1 ]; then
        echo "It was still running when it was asked."
    else
        echo "It was no longer running when it was asked."
    fi
    echo "What it said, without the first-start password:"
    grep -v -i password "$tmp/console.log" || echo "(nothing at all)"
    exit 1
fi
