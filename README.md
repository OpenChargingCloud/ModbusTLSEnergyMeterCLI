# Modbus/TLS Energy Meter

[![CI](https://github.com/OpenChargingCloud/ModbusTLSEnergyMeterCLI/actions/workflows/ci.yml/badge.svg)](https://github.com/OpenChargingCloud/ModbusTLSEnergyMeterCLI/actions/workflows/ci.yml)
[![Nightly](https://github.com/OpenChargingCloud/ModbusTLSEnergyMeterCLI/actions/workflows/nightly.yml/badge.svg)](https://github.com/OpenChargingCloud/ModbusTLSEnergyMeterCLI/actions/workflows/nightly.yml)

A simulated three-phase energy meter that speaks **Modbus/TLS** (*mbaps*, the
registered port 802) and nothing else: there is no plaintext listener, every
peer must present a client certificate, and what that peer may do is decided by
the **SunSpec role** carried in an X.509v3 extension of its certificate.

Start it on a Linux box, point a Modbus/TLS client at it, and you have a meter
to talk to - one that behaves like the real thing all the way down to refusing
the requests it ought to refuse.

It is meant to stand in for the meters that
[ChargingStationCLI](https://github.com/OpenChargingCloud/ChargingStationCLI) and
[LocalControllerCLI](https://github.com/OpenChargingCloud/LocalControllerCLI)
need for their own use cases.

This repository is the **command line**: reading arguments, building a PKI when
there is none, printing what somebody who just started it needs to know, a
prompt for whoever is at its console, and stopping on `quit`, Ctrl+C or SIGTERM.
The meter itself - the registers, the simulation, the web interface, the log,
the two APIs and the commands that prompt answers to - is a library of its own in
[`libs/ModbusTLSEnergyMeter`](libs/ModbusTLSEnergyMeter/README.md), so that a
test, a service or another program can host one without starting a process.
**What the meter is and does is described there.**


## Getting it running

```bash
git clone --recurse-submodules https://github.com/OpenChargingCloud/ModbusTLSEnergyMeterCLI.git
cd ModbusTLSEnergyMeterCLI
```

```bash
dotnet build ModbusTLSEnergyMeter.slnx
```

```bash
./run.sh --any --port 5802
```

Building needs the .NET 11 SDK and **Node 22.15 or newer**: the web interface is
bundled by webpack as part of the build. `-p:SkipFrontendBuild=true` leaves it
out and keeps the rest.

At the first start there are no certificates yet, so it builds a whole PKI for
itself under `pki/` and then listens. Everything it prints afterwards - where it
listens, which certificate it shows, which client certificates exist and what
each of them is allowed to do - is what you need to connect to it.

To check from a second terminal that it really works:

```bash
./run.sh --selftest --port 5802
```

which connects as a client, reads the whole register block and prints it:

```
  reading        127.0.0.1:5802
  as             ReadOnlySunSpec
  client cert    CN=EnergyMeter01-Client-ReadOnlySunSpec, O=OCC Energy Meters, C=DE

  manufacturer   Vanaheimr
  model          DemoMeter-3P
  options        tls-only
  version        1.0.0
  serial         EnergyMeter01
  unit address   1
  model          213 (length 24)

                 voltage      current         power
  L1               229.6 V       4.10 A        -943 W
  L2               229.2 V       4.12 A        -946 W
  L3               230.4 V       3.87 A        -892 W
  total            229.7 V      12.09 A       -2781 W

  frequency      50.00 Hz
  exported       10 Wh
  imported       0 Wh

  meter mode     2 - in front of a generator: exporting only
                 (register 40094, writable from GridServiceSunSpec up)
```

That one is a meter in front of a generator, so the power is negative and only
the exported counter moves. A meter in front of a load reads the other way
round, and one at the grid connection point reads whichever way the site is
going at that moment.

`--help` lists every option.


## Typing at it

Once it is up, the console is a prompt rather than a place that only scrolls:

```
EnergyMeter01> syncNTS
succeeded after 601 ms: 4 of 4 server(s) answered (2 required), offset +1008.6 ms, spread 4.1 ms
  ptbtime1.ptb.de  +1009.2 ms, round trip 37.0 ms, key exchange new
  ptbtime2.ptb.de  +1010.2 ms, round trip 37.0 ms, key exchange new
  ptbtime3.ptb.de  +1007.9 ms, round trip 37.0 ms, key exchange new
  ptbtime4.ptb.de  +1006.1 ms, round trip 44.4 ms, key exchange new
```

The prompt is the meter's serial number, because a meter usually runs on a
bench beside a charging station, a vehicle and often a second meter, and each
console should say which of them it is. `help` lists what can be typed, `quit`
leaves, **Tab** completes and the **up arrow** walks back through what was typed
before.

`syncNTS` is the first command, and it is **Sync now** on the **NTS** page,
typed: the same group of time servers is asked, the same entries go into
the log, and the same result is left behind for the page to show as the last
synchronisation. The one entry that differs says who asked - the page names the
account that pressed the button, the prompt says it was somebody at the command
line. Neither of them steps the clock.

With one of the meter's time servers after it, it is that server's **Test**
button instead: one server, on the ports it is configured with, and every step
of the key exchange and the time request with when it happened. Only a server of
this meter is tested; anything else is answered with the ones there are, and
nothing is asked. **Tab** offers the meter's own as soon as the command is
typed, completing as far as their names agree.

The key exchange is TLS, and the test says what its certificate claims and
whether that held up: the session, then every certificate of the chain as this
machine built it - the server's, the intermediates', the root's - each with both
ends of its validity and the days it has left, the root's SHA-256 fingerprint,
and the verdict with its reasons. The root is there as much as the server's
certificate because a root can be pinned, and a pinned root that runs out stops
everything relying on it; which root the chain ends at depends on the machine's
trust store. A certificate that is refused is described just the same, before
the exchange is said to have failed.

```
EnergyMeter01> syncNTS ptbtime2.ptb.de
ptbtime2.ptb.de answered, 1461 ms altogether:
     +1 ms  Asking ptbtime2.ptb.de: key exchange on port 4460, time on port 123, 10 second(s) allowed.
   +597 ms  'ptbtime2.ptb.de' resolves to 192.53.103.104, 2001:0638:0610:be01:0000:0000:0000:0104.
   +597 ms  Key exchange over TLS ...
  +1339 ms  Connected to 192.53.103.104, of 2 address(es) that were offered.
  +1339 ms  Where the time went: name 78 ms, TCP 62 ms, TLS 527 ms, key exchange 36 ms.
  +1352 ms  TLS 1.3, TLS_AES_128_GCM_SHA256, ALPN ntske/1.
  +1354 ms  Server certificate: CN=ptbtime2.ptb.de, for ptbtime2.ptb.de; RSA 3072-bit, sha256RSA; valid 2026-08-09 03:05:52 to 2026-11-07 03:05:51 UTC, 43 day(s) left.
  +1355 ms  Intermediate CA: CN=YR1, O=Let's Encrypt, C=US; RSA 2048-bit, sha256RSA; valid 2025-09-03 00:00:00 to 2028-09-02 23:59:59 UTC, 709 day(s) left.
  +1355 ms  Intermediate CA: CN=Root YR, O=ISRG, C=US; RSA 4096-bit, sha256RSA; valid 2026-05-13 00:00:00 to 2032-09-02 23:59:59 UTC, 2170 day(s) left.
  +1355 ms  Root CA: CN=ISRG Root X1, O=Internet Security Research Group, C=US; RSA 4096-bit, sha256RSA; valid 2015-06-04 11:04:38 to 2035-06-04 11:04:38 UTC, 3174 day(s) left.
  +1355 ms  The root's SHA-256 fingerprint: 96bcec06264976f37460779acf28c5a7cfe8a3c0aae11a8ffcee05c0bddf08c6.
  +1355 ms  Validated: the chain ends at a root this machine trusts, nothing in it is revoked (asked online), and 'ptbtime2.ptb.de' is one of the server certificate's names.
  +1367 ms  The key exchange succeeded: AES_SIV_CMAC_256, 8 cookie(s).
  +1367 ms  It named no NTP server of its own, so the time is asked of this host.
  +1367 ms  Authenticated NTP request ...
  +1459 ms  Answered by 192.53.103.104:123; 8 cookie(s) left, and a fresh one came back.
  +1459 ms  Round trip 26.9 ms.
  +1460 ms  This meter's clock is +1050.0 ms off what ptbtime2.ptb.de says.
  +1460 ms  The clock was not stepped: that is a different thing, with every signed reading hanging off it, and not something a test does by surprise.
```

Four commands are the meter's own. `showMeterValues` says what it is measuring,
`showConnections` who is connected over Modbus/TLS - with the SunSpec role in
the certificate each client showed - and `readRegisters` and `writeRegisters`
read and write holding registers as a Modbus client would:

```
EnergyMeter01> readRegisters 40000 2
40000  0x5375  21365          "Su"
40001  0x6E53  28243          "nS"
EnergyMeter01> writeRegisters 40094 1
Register 40094 written: 0x0001.
EnergyMeter01> writeRegisters 40052 0x4142
Register 40052 was answered with IllegalDataAddress: nothing was written.
EnergyMeter01> showConnections
Nobody is connected to this meter over Modbus/TLS.
```

Writing register 40094 is the meter mode changed, as from the web page or by
a Modbus client, and every write - the refused one as well - is in the log
book with who typed it. A register of the simulation can be named as SunSpec
names it - `readRegisters TotWhImp`, `writeRegisters MeterMode 1` - and
**Tab** completes the name. Who is connected is also the **Connections** page
of the web interface. The library's README says what each command needs of
an account that types it over SSH, under
[The command line](libs/ModbusTLSEnergyMeter/README.md#the-command-line).

The log keeps writing while you type, from whichever thread did the thing it is
reporting, and your half-typed line survives it: the line is taken off the
screen, the entry is written whole, and the line comes back with the cursor
where it was.

Where there is no terminal - from a script, under a service manager, in CI, or
with the output going into a file or through `| tee` - there is no prompt, and
the meter runs until it is stopped, exactly as it did before.


## Typing at it over SSH

The same prompt is served over SSH, on port 22351 — twenty thousand above the
web interface's — and on the addresses the web interface listens on: the
loopback, or every address with `--any`. Nothing else is: no shell of the
machine, no tunnels, and of files only the log files - see
[Its log files over SFTP](#its-log-files-over-sftp). `--ssh-port` moves it,
`--no-ssh` switches it off.

Whoever signs in is an account of the energy meter, under its name, with a key
of its own. The first start makes `root`, and the way recommended is to bring
root your own public key with that very start:

```
dotnet run --project ModbusTLSEnergyMeterCLI -- --authorize-ssh-key root=C:\Users\you\.ssh\id_ed25519.pub
```

Without it, the first start makes up a key pair for `root`, lets its public key
in and prints the private key once, below the password - see
[The first administrator](#the-first-administrator). Save the lines from
`BEGIN` to `END` as a file only you can read, and replace that key with your own
later: it was on a console, and on whatever recorded the console. The switch
works at any later start as well.

An OpenSSH `.pub` goes in as it is, and so does what PuTTYgen saves with *Save
public key*. The key is kept with the account, beside its password, and the
`sshKeys` command lists, adds and removes the keys of an account:

```
sshKeys root
sshKeys root add ssh-ed25519 AAAAC3Nza... you@laptop
sshKeys root remove SHA256:Mb2s
```

A key is removed by its fingerprint or the beginning of it, and a key removed is
locked out at once. Options in front of a key, `from=` and `expiry-time=` among
them, hold as in OpenSSH's `authorized_keys`. At the console every account's
keys can be managed; over SSH an account manages its own. `apiKeys` does the
same for the account's API keys, and shows a new one once only. Then:

```
ssh -p 22351 root@127.0.0.1
```

or, in PuTTY, host `127.0.0.1`, port `22351`, *Connection → Data → Auto-login
username* `root`, and the private key under *Connection → SSH → Auth →
Credentials*. The first time, PuTTY asks whether to trust the energy meter's
host key: the banner prints its fingerprint under `SSH`, to compare it with.

On the web interface, *Configuration -> SSH server* shows whether it runs and
where, its host key with the fingerprint and the `known_hosts` line, who is
connected and every account's keys, and switches it on or off, moves it or
opens it to passwords at once. It is the administrators' page: what it lists is
the accounts by another name, which a viewer or an auditor is not shown. A
`--no-ssh` or `--ssh-port` given at the start wins over what is saved there,
and the page says so.

Everything works as at the console — Tab, the history, the log above the line
being typed — with three differences. `quit`, `exit` and Ctrl+D leave the
session, and the energy meter keeps running. The account may do what its roles
let it do on the web interface, and the log names it: "'root' at the command
line over SSH asked this energy meter to synchronise its time.", tagged `cli`
and `ssh`. And the session's log starts at the console's level and is its own:
`log debug` shows everything here, `log off` nothing, for this session alone.
`who` says who else is signed in.

### Its log files over SFTP

The same SSH server serves the log files over SFTP - `sftp`, `scp`, WinSCP or
FileZilla, with an account's key as above. Unlike most programs of a node, the
energy meter does so unless the configuration file, or the checkbox on
*Configuration -> SSH server*, says otherwise:

```json
"ssh": { "sftp": false }
```

Switched off, it ends the SFTP sessions that are open; with `--no-ssh` there
is no SFTP either. Two folders are shown, to an account that may read the log
(`log:read`), and nothing else of the machine:

| Folder | Shows |
|---|---|
| `/logs` | the log files, `<prefix>-yyyy-MM-dd.log` |
| `/logs/metrological` | the log book's day files and `signing-key.pub.pem`, to check its chain elsewhere - never `signing-key.pem` beside them |

Both are read only, for administrators too: the logs are evidence. With
`--log-days 0` there are no files to show. Who downloaded what, and from
where, is in the log.


## What the command line decides

### Which meter this is

```bash
./run.sh --meter-mode import --serial GridMeter7
```

`--meter-mode` says where this meter sits, and therefore which way energy flows
through it: `net` at the grid connection point (it draws at night and feeds back
around noon, so the power is signed and both counters move), `import` in front
of a load - which is what a charging station's meter is - or `export` in front
of a generator, which reads zero at night because the sun is down. It can be
changed afterwards through register 40094 or on the web page.

`--sim-day <minutes>` compresses the simulated day, so that a whole one can be
watched over a coffee instead of over a day. It speeds up the load and the sun
only; the energy counters still count real seconds.

### Where it listens

`--port` for Modbus/TLS, `--http-port` for the web interface, `--any` to listen
on every address rather than on the loopback - which applies to both.

`--https` serves the web interface over TLS. Its certificate is **its own**,
told in the certificate store that it is for the web interface: what a charging
station checks and what a browser checks come from different places and are
never the same file. At the first start the meter signs one for itself so that
the page can be reached at all - a browser will say it does not know who signed
it, and it is right. Ask for a proper one on the Certificates page, and it takes
over the moment it is valid.

### Where it keeps things

`--data` for the accounts, the log and the certificate store, `--config` for
the name servers, the time servers and the meter this one stands in front of, if
any (`upstream`), `--pki` for the certificates this meter is
bootstrapped with. All three default to a directory beside the repository root,
and all three are ignored by git: the generated PKI holds private keys for a
simulator, but private keys all the same. So it is kept like the data: at every
start the PKI's directory is made its owner's alone with everything in it - on
Unix the directory 0700 and its files 0600, on Windows an access control list
for the account the meter runs under, SYSTEM and the administrators, which
everything in it inherits - a PKI an older version left open included.

The certificate this meter was started with is put into the certificate store at
the first start, as what the Modbus/TLS listener shows, and the CA it was started
with as a CA its clients may be issued by - so that from then on there is one
place that decides what is shown and who is let in, and a meter started the old
way needs nothing done to it. At every start after, both are found there and
left as they are: what somebody did with them since stands.

`--log-days` is how many days of the log files stay on disk, thirty unless it
says otherwise. The log book beside them - the entries that are evidence,
signed and chained - is kept whole. `0` writes neither, and keeps the log in
memory only.


## Checking it

```bash
./run.sh --selftest [<role>] --port 5802
```

connects as a client with one of the generated certificates, walks the whole
path a real client walks - TLS, the client certificate, the role in it, the
authorization policy and the register map - and prints what the meter said. The
shortest answer to "is the thing I just started on that Linux box actually
working".

Running it with the certificate that carries no role is how you check the policy
still holds:

```bash
./run.sh --selftest NO-ROLE --port 5802
```

That one passes when the meter **refuses**.

[CI](.github/workflows/ci.yml) asks both on every push, of a meter it has just
started on Debian with the PKI that first start built: the first has to read the
registers, the second has to be refused.

```bash
./run.sh --verify-log
```

does not serve anything: it walks the log book on disk and checks every line
against its own hash, the line before it and the signature, then says what it
found and prints the head of the chain. It looks in `logs/` below `--data`, or
in the directory given after it - `--verify-log /var/log/modbustlsenergymeter`
for a meter running under systemd. What that is worth, and what it is not, is
[in the library's README](libs/ModbusTLSEnergyMeter/README.md#and-it-is-signed).


## The port

802 is the port IANA registered for Modbus/TLS, and it is also below 1024, so on
Linux binding it takes either root or a capability granted once:

```bash
sudo setcap cap_net_bind_service=+ep ModbusTLSEnergyMeterCLI/bin/Release/net11.0/cloud.charging.open.EnergyMeters.ModbusTLS.CLI
```

`--port` picks another one when neither is wanted - or run it under systemd,
whose unit may bind it.


## Running under systemd

Step by step, from a fresh machine to a meter that starts at boot - building,
the SSH key, the unit, the first password, the readers' certificates, updating
and removing it: **[docs/systemd.md](docs/systemd.md)**. In short:

```bash
dotnet publish ModbusTLSEnergyMeterCLI --configuration Release --runtime linux-x64 --self-contained --output /opt/modbustlsenergymeter
/opt/modbustlsenergymeter/cloud.charging.open.EnergyMeters.ModbusTLS.CLI --systemd-unit --any --hostname meter7.lan \
    --authorize-ssh-key root=/etc/modbustlsenergymeter/you.pub > /etc/systemd/system/modbustlsenergymeter.service
mkdir -p /etc/modbustlsenergymeter; cp you.pub /etc/modbustlsenergymeter/
systemctl daemon-reload
systemctl enable --now modbustlsenergymeter
journalctl -u modbustlsenergymeter -f
```

`--systemd-unit` writes the unit instead of starting the meter, and starts it
with the rest of the command line; the files that names are not looked at,
for they are on the machine the unit is for. The unit is WWCP_Node's - [its
README says what each line is for](libs/WWCP_Node/README.md#running-under-systemd) -
told the meter's ports: port 802 is below 1024, so the unit gives the meter
`CAP_NET_BIND_SERVICE` and nothing else, and the meter runs as a user systemd
makes for it. Where `--data`, `--pki` or `--config` name an absolute path, the
unit makes it writable (`ReadWritePaths=`); a relative one lies in the state
directory and needs nothing.

Started by systemd, the meter

- has **no prompt** at the console; its command line is served over SSH alone,
- tells systemd `READY=1` once it listens, `STOPPING=1` when it is to stop, and
  `WATCHDOG=1` where the unit asks for a watchdog,
- keeps its PKI, its data and its configuration in
  `/var/lib/modbustlsenergymeter`, for itself alone,
- writes its log files and its log book to `/var/log/modbustlsenergymeter` -
  unless `--data` says where its data is, then below that as anywhere else,
- writes its log entries into the journal with their priority, from `<4>`
  for a warning down to `<7>` for debug, and no time of its own - the banner
  goes in as info,
- and at a first start without `--authorize-ssh-key` puts the password, and
  the private key made up for `root`, into
  `/var/lib/modbustlsenergymeter/first-start.txt` (0600) instead of the
  journal, which the groups adm and systemd-journal may read: read it once
  with `sudo cat`, then delete it.

The client certificates of the PKI the first start built are in
`/var/lib/modbustlsenergymeter/pki`, readable by root.

systemd can also hold the ports itself and hand them over when it starts the
meter (socket activation): `--systemd-socket` writes that `.socket` unit, with
Modbus/TLS, the web interface, SSH and - where the meter's configuration file
switches it on - the WebSocket server of what reads the meter. The ports then
stay open while the meter restarts, a reader that connects meanwhile waits
rather than being refused, and 802 is bound by systemd - see
[docs/systemd.md](docs/systemd.md#holding-the-ports-in-systemd-optional).


## Reaching it from another machine

The generated meter certificate covers `localhost`, `<name>.local` and both
loopback addresses. A client on a different machine checks the name it dialled
against that certificate, so tell the PKI which names and addresses those are:

```bash
./run.sh --any --regenerate-pki --name GridMeter7 --hostname meter7.lan --ip 192.168.7.20
```

`--hostname` and `--ip` are repeatable, and only reach a certificate while it is
being built - so an existing PKI needs `--regenerate-pki`, which invalidates
every client certificate handed out so far.

`--server-pfx`, `--pfx-password` and `--client-ca` use certificates from
somewhere else instead, and then nothing is generated at all.


## The first administrator

At the first start there are no accounts, so one is made and its password
printed once - and, with SSH on and no `--authorize-ssh-key root=...`, the
private key of an SSH key pair made up for it, below the box (see
[Typing at it over SSH](#typing-at-it-over-ssh)):

```
  +- First start: there were no accounts, so an administrator was made -------
  |  user      root
  |  password  FNCiigxUCU5wLo_3Q1Ma3dSqz9ooO1fz
  |  It is shown here once and kept only as a hash. Write it down.
  +---------------------------------------------------------------------------
```

That account is in the group `systemadmin`, and the web interface is at
`http://127.0.0.1:2351/` unless `--http-port` or `--any` said otherwise. A data
directory from before the meter was a node keeps its accounts, and each keeps
the role it had - see
[From before the groups](libs/ModbusTLSEnergyMeter/README.md#from-before-the-groups).

It is not meant to stay the only one. Under Configuration -> Accounts it makes
more and gives each a role, three of which change nothing at all - so that
somebody who has to watch this meter does not have to be handed the account that
can also clear its energy counters. The last administrator cannot be demoted or
removed: a meter with none left is one nothing can be done to from a browser
again.


## Repository

| | |
|---|---|
| `ModbusTLSEnergyMeterCLI/` | the arguments, the PKI bootstrap, the banner, `--selftest`, `--verify-log`, and the prompt with its commands in `CLI/` |
| `libs/ModbusTLSEnergyMeter/` | [the meter itself](libs/ModbusTLSEnergyMeter/README.md) |
| `libs/WWCP_Node/` | what every OpenChargingCloud program with a web interface is: the accounts, the log and the log book, name resolution, the clock and its time servers |
| `libs/Hermod/` | HTTP, DNS, and the SunSpec Modbus/TLS frontend and device |
| `libs/Norn/` | the NTS client |
| `libs/Urdr/` | RFC 3161 time stamps, which WWCP_Node builds on |
| `libs/Styx/` | collections, pipes, and the command line the prompt is built on |
| `libs/MetrologicalCBOR.NET/` | CBOR with SI units and uncertainties, which Styx, COSE.NET and DCC.NET build on |
| `libs/COSE.NET/` | COSE signatures and keys, for WWCP_Core and ChargyCore |
| `libs/DCC.NET/` | digital calibration certificates of the PTB, for ChargyCore |
| `libs/TOTP.NET/` | time-based one-time passwords, which Hermod signs in with |


### Acknowledgements

This software is partly sponsored by the [NLnet Zero Commons Fund](https://nlnet.nl/commonsfund/) as part of the [EVQI](https://nlnet.nl/project/EVQI/) project and within this tested against the [Apache PLC4x](https://plc4x.apache.org) project.    
It is also part of the security extensions for the **Open Charge Point Protocol**.


## Your participation

This software is Open Source under the **Affero GPL 3.0 license**.
We appreciate your participation in this ongoing project, and your help to
improve it and the e-mobility ICT in general. If you find bugs, want to
request a feature or send us a pull request, feel free to use the normal
GitHub features to do so. For this please read the Contributor License
Agreement carefully and send us a signed copy or use a similar free and
open license.
