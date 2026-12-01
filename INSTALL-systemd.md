# Installing the meter as a systemd service

From a fresh Linux machine to a meter that starts at boot, runs as a user of
its own and is reached over the network. What each line of the unit does is in
[WWCP_Node's README](libs/WWCP_Node/README.md#running-under-systemd), what the
meter does differently under systemd in
[the README](README.md#running-under-systemd).

The commands below call the service `modbustlsenergymeter`, the machine
`meter7.lan` with the address `192.168.7.20`, and run as root (`sudo -i`).


## 1. What the machine needs

- Linux with **systemd 247 or newer** - Debian 11, Ubuntu 22.04, RHEL 9 and
  anything later. `systemctl --version` says which.
- To build: the **.NET 11 SDK**, **Node 22.15 or newer** and git - on this
  machine or on any other one, see step 2. To run: nothing, the build below
  brings its .NET runtime along.
- Ports **802** (Modbus/TLS), **2351** (the web interface) and **22351** (the
  command line over SSH) open towards whoever reads and administers the meter.


## 2. Build it

```bash
git clone --recurse-submodules https://github.com/OpenChargingCloud/ModbusTLSEnergyMeter.git
cd ModbusTLSEnergyMeter
dotnet publish ModbusTLSEnergyMeterCLI --configuration Release --runtime linux-x64 --self-contained \
    --output /opt/modbustlsenergymeter
```

`linux-arm64` instead of `linux-x64` for a Raspberry Pi 4 or 5 and other
64-bit ARM boards. Built on another machine, copy `/opt/modbustlsenergymeter`
over as it is, to the same path.

`/opt/modbustlsenergymeter` holds the program alone. Nothing is ever written
there: the service may not, and an update replaces it whole.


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
/opt/modbustlsenergymeter/ModbusTLSEnergyMeterCLI --systemd-unit --any \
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

Have a look at the unit before you start it - it is meant to be read.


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
/opt/modbustlsenergymeter/ModbusTLSEnergyMeterCLI --selftest --pki /var/lib/modbustlsenergymeter/pki --port 802
```


## 8. Check the log book

The log book - the entries that are evidence, signed and chained - is in
`/var/log/modbustlsenergymeter`. The **Check the log** button on the
Metrological log page of the web interface checks it, and so does

```bash
/opt/modbustlsenergymeter/ModbusTLSEnergyMeterCLI --verify-log /var/log/modbustlsenergymeter
```


## Holding the ports in systemd (optional)

systemd can hold the meter's ports itself and hand them over when it starts
the meter (socket activation). `--systemd-socket` writes that `.socket` unit -
with the same address switches as the service, `--any` or `--listen`, and the
same ports:

```bash
/opt/modbustlsenergymeter/ModbusTLSEnergyMeterCLI --systemd-socket --any \
    > /etc/systemd/system/modbustlsenergymeter.socket
systemctl daemon-reload
systemctl stop modbustlsenergymeter
systemctl enable --now modbustlsenergymeter.socket
systemctl start modbustlsenergymeter
```

The meter is stopped first: while it runs it has the ports, and systemd could
not bind them.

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
/opt/modbustlsenergymeter/ModbusTLSEnergyMeterCLI --systemd-socket --any \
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


## Updating

```bash
cd ModbusTLSEnergyMeter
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
