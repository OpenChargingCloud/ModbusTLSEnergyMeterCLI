# The meter as a systemd service

From a fresh Linux machine to a meter that starts at boot, runs as a user of
its own and is reached over the network. What each line of the unit does is in
[WWCP_Node's README](../libs/WWCP_Node/README.md#running-under-systemd), what the
meter does differently under systemd in
[the README](../README.md#running-under-systemd).

The commands below call the service `modbustlsenergymeter`, the machine
`meter7.lan` with the address `192.168.7.20`, and run as root (`sudo -i`).


## What the service does

- **`Type=notify`.** The meter tells systemd `READY=1` once Modbus/TLS, the web
  interface and SSH listen, so `systemctl start` - and every unit ordered after
  it - waits for that, not just for the process. Told to stop, it says
  `STOPPING=1`.
- **The watchdog.** With `WatchdogSec=` in the unit, the meter checks in at
  half that interval, and systemd restarts it when the check-ins stop.
- **The journal.** Every line carries its priority:
  `journalctl -u modbustlsenergymeter -p warning` shows warnings and worse.
- **Its own files.** Its configuration, accounts, PKI and SSH host key go to
  `/var/lib/modbustlsenergymeter`, its log files and its log book to
  `/var/log/modbustlsenergymeter`. Both belong to the service alone.
- **No prompt.** systemd gives the meter no terminal; its command line is
  served over SSH alone, on port 22351 by default.
- **Hardening.** It runs as a user made for it (`DynamicUser=yes`) and sees
  the rest of the system read-only. Its one capability is
  `CAP_NET_BIND_SERVICE`, for Modbus/TLS on 802; with the ports held by
  systemd (below) it needs none for 802 at all.


## 1. What the machine needs

- Linux with **systemd 247 or newer** - Debian 11, Ubuntu 22.04, RHEL 9 and
  anything later. `systemctl --version` says which.
- To build: the **.NET 11 SDK**, **Node 22.15 or newer** and git - on this
  machine or on any other one, see step 2. To run: no .NET - the build below
  brings its runtime along - but two packages a minimal system may lack:
  **ICU** (`libicu76` on Debian 13, `libicu72` on Debian 12, `libicu` on
  RHEL), without which the program aborts at once with exit status 134, even
  for `--systemd-unit`; and **procps**, whose `/bin/kill` the unit reloads the
  meter with.

  ```sh
  sudo apt install libicu76 procps
  ```
- Ports **802** (Modbus/TLS), **2351** (the web interface) and **22351** (the
  command line over SSH) open towards whoever reads and administers the meter.


## 2. Build it

```bash
git clone --recurse-submodules https://github.com/OpenChargingCloud/ModbusTLSEnergyMeterCLI.git
cd ModbusTLSEnergyMeterCLI
dotnet publish ModbusTLSEnergyMeterCLI --configuration Release --runtime linux-x64 --self-contained \
    --output /opt/modbustlsenergymeter
```

`linux-arm64` instead of `linux-x64` for a Raspberry Pi 4 or 5 and other
64-bit ARM boards. Built on another machine, copy `/opt/modbustlsenergymeter`
over as it is, to the same path.

The program is `/opt/modbustlsenergymeter/cloud.charging.open.EnergyMeters.ModbusTLS.CLI`.
`/opt/modbustlsenergymeter` holds it alone. Nothing is ever written there: the
service may not, and an update replaces it whole.


## 3. Bring your SSH key

```bash
mkdir -p /etc/modbustlsenergymeter
cp you.pub /etc/modbustlsenergymeter/
```

`you.pub` is the public half of your key - `~/.ssh/id_ed25519.pub` on the
machine you work from. With it, the account `root` of the meter lets you in over
SSH from the first start on. Without it, the first start makes a key pair up for
you, and you have to read its private half off the machine (step 6).


## 4. Write the unit

```bash
/opt/modbustlsenergymeter/cloud.charging.open.EnergyMeters.ModbusTLS.CLI --systemd-unit --any \
    --hostname meter7.lan --ip 192.168.7.20 \
    --authorize-ssh-key root=/etc/modbustlsenergymeter/you.pub \
    > /etc/systemd/system/modbustlsenergymeter.service
```

Everything after `--systemd-unit` is what the service starts the meter with:

- `--any` - listen on every address rather than on 127.0.0.1 alone, which no
  other machine could reach.
- `--hostname` and `--ip` - the names and addresses a reader dials, which go
  into the meter certificate the first start builds. A reader checks the name
  it dialled against that certificate, and refuses a meter it does not find
  there. Repeatable.
- `--name`, `--serial`, `--meter-mode`, `--port`, `--http-port`, `--ssh-port`
  and the others of `--help` as you need them. A port below 1024 gets the one
  capability the unit grants; an absolute path given to `--data`, `--pki` or
  `--config` is made writable.

Have a look at the unit before you start it - it is meant to be read. To turn
the watchdog on, uncomment `WatchdogSec=30s` in it.


## 5. Start it

```bash
systemctl daemon-reload
systemctl enable --now modbustlsenergymeter
systemctl status modbustlsenergymeter
```

`enable --now` returns once the meter has told systemd it listens; the first
start takes a few seconds longer, as it builds a PKI. `status` says `active
(running)` and, below, where its web interface and its command line are.

```bash
journalctl -u modbustlsenergymeter -f
```

follows its log; `journalctl -u modbustlsenergymeter -p warning` shows only
what went wrong.


## 6. Sign in

Over SSH, with the key of step 3:

```bash
ssh -p 22351 root@meter7.lan
```

The web interface is `http://meter7.lan:2351/`, the account `root`. Its password
was made up at the first start and is **not** in the journal, which everybody in
the groups `adm` and `systemd-journal` may read. It is in a file only root can
read:

```bash
cat /var/lib/modbustlsenergymeter/first-start.txt
rm /var/lib/modbustlsenergymeter/first-start.txt
```

Write the password down, then delete the file. Where step 3 was left out, the
private key made up for `root` is in that file as well - save it as a file only
you can read before you delete it.


## 7. Hand the readers their certificates

A reader proves who it is and what it may do with a client certificate of the
meter's PKI. The first start made one for each SunSpec role:

```bash
ls /var/lib/modbustlsenergymeter/pki
```

`client-ReadOnlySunSpec.pfx`, `client-GridServiceSunSpec.pfx`,
`client-NetworkAdministratorSunSpec.pfx` and
`client-SuperAdministratorSunSpec.pfx`, each with the password `demo`, and
`ca.crt`, the root of the meter certificate, for a reader that checks the meter
against it - or `server.crt`, for one that pins the meter. Copy each reader
the one of its role and nothing more: the directory also holds the keys of the
CAs, and whoever has those issues themselves any role.

Whether a reader gets through, asked from the meter's own machine:

```bash
/opt/modbustlsenergymeter/cloud.charging.open.EnergyMeters.ModbusTLS.CLI --selftest --pki /var/lib/modbustlsenergymeter/pki --port 802
```


## 8. Check the log book

The log book - the entries that are evidence, signed and chained - is in
`/var/log/modbustlsenergymeter`. The **Check the log** button on the
Metrological log page of the web interface checks it, and so does

```bash
/opt/modbustlsenergymeter/cloud.charging.open.EnergyMeters.ModbusTLS.CLI --verify-log /var/log/modbustlsenergymeter
```


## Holding the ports in systemd (optional)

systemd can hold the meter's ports itself and hand them over when it starts
the meter (socket activation). `--systemd-socket` writes that `.socket` unit -
with the same address switches as the service, `--any` or `--listen`, and the
same ports:

```bash
/opt/modbustlsenergymeter/cloud.charging.open.EnergyMeters.ModbusTLS.CLI --systemd-socket --any \
    > /etc/systemd/system/modbustlsenergymeter.socket
systemctl daemon-reload
systemctl stop modbustlsenergymeter
systemctl enable --now modbustlsenergymeter.socket
systemctl start modbustlsenergymeter
```

The meter is stopped first: while it runs, systemd refuses to start the socket
unit (`Socket service modbustlsenergymeter.service already active, refusing`).

It holds Modbus/TLS (802), the web interface and SSH - on 127.0.0.1, or
with `--any` on every address of IPv4 and IPv6. Then

- the ports are open before the meter is, and stay open while it restarts: a
  reader that connects meanwhile waits rather than being refused,
- a meter that is not running is started by the first connection,
- 802 is bound by systemd, and the capability of the service is no longer
  used for it.

Where the meter's configuration file switches the WebSocket server of what
reads the meter on (`webSocketServer`), its port is held as well:
`--systemd-socket` reads the file the service is started with -
`/var/lib/modbustlsenergymeter/configuration.json`, or the one `--config`
names - and says on the terminal what it found. Switched on, or moved to
another port, later, the `.socket` unit is written again:

```bash
systemctl stop modbustlsenergymeter.socket
systemctl stop modbustlsenergymeter
/opt/modbustlsenergymeter/cloud.charging.open.EnergyMeters.ModbusTLS.CLI --systemd-socket --any \
    > /etc/systemd/system/modbustlsenergymeter.socket
systemctl daemon-reload
systemctl start modbustlsenergymeter.socket
systemctl start modbustlsenergymeter
```

Until then the meter opens that port itself, as it does without socket
activation.

The journal says `Modbus/TLS accepts on the socket systemd handed over`, and
names every socket that no listener of the meter took.

With the socket enabled, `systemctl stop modbustlsenergymeter` alone does not
keep the meter stopped - the next connection starts it again. Stop the
socket first, as updating and removing below say.


## Reloading

```bash
systemctl reload modbustlsenergymeter
```

opens the log file anew - for logrotate - and reads the certificates, the
connections and the accepted chains again, without a restart. Not the ports,
nor anything else of the configuration file: that needs
`systemctl restart modbustlsenergymeter`.


## Updating

```bash
cd ModbusTLSEnergyMeterCLI
git pull --recurse-submodules
systemctl stop modbustlsenergymeter
rm -rf /opt/modbustlsenergymeter
dotnet publish ModbusTLSEnergyMeterCLI --configuration Release --runtime linux-x64 --self-contained \
    --output /opt/modbustlsenergymeter
systemctl start modbustlsenergymeter
```

With the ports held by systemd, stop `modbustlsenergymeter.socket` first as
well, and start it again last - or the first reader to connect starts the meter
halfway through.

What the meter keeps - its PKI, accounts, configuration, SSH host key and log
book - is in `/var/lib` and `/var/log` and stays as it is. Write the unit again
(step 4) only to change what the meter is started with, and
`systemctl daemon-reload` after it.

A unit written before the program was called
`cloud.charging.open.EnergyMeters.ModbusTLS.CLI` starts
`/opt/modbustlsenergymeter/ModbusTLSEnergyMeterCLI`, which an update no longer
brings: write it again (step 4, and the socket unit too where there is one).


## Removing it

```bash
systemctl disable --now modbustlsenergymeter
rm /etc/systemd/system/modbustlsenergymeter.service
systemctl daemon-reload
rm -rf /opt/modbustlsenergymeter /etc/modbustlsenergymeter
```

With the ports held by systemd, `systemctl disable --now
modbustlsenergymeter.socket` and remove `modbustlsenergymeter.socket` too,
before the rest.

That leaves what it kept. Only when that is no longer wanted - the log book is
evidence:

```bash
rm -rf /var/lib/private/modbustlsenergymeter /var/log/private/modbustlsenergymeter \
       /var/lib/modbustlsenergymeter /var/log/modbustlsenergymeter
```


## When something is wrong

`systemctl status modbustlsenergymeter` and
`journalctl -u modbustlsenergymeter -p warning` say first what went wrong.

| What you see | What it means |
|---|---|
| `status=203/EXEC` when it starts | The unit starts a program that is not there - a unit from before the program's new name, or `/opt/modbustlsenergymeter` copied elsewhere. Write the unit again (step 4). |
| Exit status 134 (`SIGABRT`), also for `--systemd-unit`, and `Couldn't find a valid ICU package` | ICU is missing. Install it (step 1). |
| `systemctl reload modbustlsenergymeter` fails with `status=203/EXEC` | `/bin/kill` is missing. Install `procps` (step 1). |
| Exit status 1 or 2, and systemd does not restart it | The meter refused its command line or its configuration, or a port is held by somebody else. Starting again changes none of that, so the unit does not; the reason is the last line in the journal. |
| `systemctl enable --now modbustlsenergymeter.socket` fails, the journal says `Socket service modbustlsenergymeter.service already active, refusing` | The meter still runs. Stop it first, as above. |
| `could not start: This meter has no valid Modbus/TLS certificate`, after `... its ECDSA P-256 key cannot be presented over TLS by this machine` | A unit without `Environment=HOME=` - written by a version before that line. The user systemd makes up has no home, and .NET wants one for every TLS handshake. Write the unit again (step 4). |
| `... nobody is accepted on it` in the journal | The socket unit holds a port that no listener of the meter has - the unit was written for other switches or another configuration than the meter runs with. Write it again with the same switches as the service. |
| A reader refuses the meter's certificate | The name or address it dials is not in the meter certificate. Give `--hostname` and `--ip` as the readers dial it, and build the PKI again. |
| `Read-only file system`, naming a path below `/opt/modbustlsenergymeter` | Something tried to write beside the program. Nothing of the meter should; please report it. |


## Under the hood

The meter does not use libsystemd. WWCP_Node speaks the protocol itself -
environment variables, one datagram socket and file descriptors from 3 up - so
every kind of node has it:

- [SystemdEnvironment](../libs/WWCP_Node/WWCP_Node/Systemd/SystemdEnvironment.cs)
  reads what systemd tells the process: `INVOCATION_ID`, `NOTIFY_SOCKET`,
  `WATCHDOG_USEC`, `JOURNAL_STREAM`, `STATE_DIRECTORY`, `LOGS_DIRECTORY`,
  `LISTEN_FDS`.
- [SystemdNotifier](../libs/WWCP_Node/WWCP_Node/Systemd/SystemdNotifier.cs)
  sends `READY=1`, `STOPPING=1` and `WATCHDOG=1`.
- [SystemdSockets](../libs/WWCP_Node/WWCP_Node/Systemd/SystemdSockets.cs)
  takes over the sockets of the `.socket` unit, and each listener takes its own
  by its port. The meter's Modbus/TLS listener takes its socket with
  `HandedOverSocketFor(Port, What)` and hands it to Hermod's
  `ModbusTlsFrontend.ListenOn`.
- [SystemdUnit](../libs/WWCP_Node/WWCP_Node/Systemd/SystemdUnit.cs) writes the
  units; the meter's
  [MeterSystemdUnit](../libs/ModbusTLSEnergyMeter/ModbusTLSEnergyMeter/CommandLine/MeterSystemdUnit.cs)
  tells it its ports - 802 among them, for the capability - and the
  `ListenStream=` lines of Modbus/TLS and of what reads the meter.
