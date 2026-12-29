# ModbusTLSEnergyMeterCLI

The command line program of the OpenChargingCloud Modbus/TLS Energy Meter: a
simulated SunSpec meter that speaks Modbus only over TLS (port 802), signs its
readings and charging sessions (OCMF, Alfen), keeps a signed log book, and is
the reference meter of the white papers in
[Whitepapers → SecureModbus](https://github.com/OpenChargingTechnology/Whitepapers/tree/master/SecureModbus).
This repository is the program and the pins; the meter itself is the submodule
`libs/ModbusTLSEnergyMeter`.

## Orientation

- `README.md` - running it, the command line, SSH and SFTP, systemd, the first
  administrator.
- `libs/ModbusTLSEnergyMeter/README.md` - what the meter does, in full: the
  registers, roles, the JSON API, certificates, signed values, the session
  model 64900 (start, stop, tariff change), the log, and the honest list
  "What it does not do yet". Read the section you are about to change.
- `ModbusTLSEnergyMeterCLI/` - `Program.cs`, `MeterCLIOptions.cs` (the
  arguments), `SelfTest.cs` (`--selftest`, `--verify-log`). The commands of the
  prompt live in the library, `ModbusTLSEnergyMeter/CommandLine/`.
- `libs/ModbusTLSEnergyMeter/ModbusTLSEnergyMeter/Frontend/` - the web
  interface: TypeScript, SCSS, lit-html, webpack. `@node/*` is the frontend
  every node shares, `libs/WWCP_Node/Frontend/src/`.
- `docs/systemd.md`, `scripts/smoke-test.sh` - running it as a service, and
  what CI checks of the running program.
- `libs/WWCP_Node` - what every node is: accounts, roles, the certificate
  store, the log and log book, name resolution, time servers, SSH.
  `libs/Hermod` - Modbus/TLS, HTTP, SSH, DNS, TLS.

## Build and test

Clone with `--recurse-submodules`. .NET 11 SDK; Node 22.15 or newer for the
frontend (CI uses 24).

```sh
dotnet build ModbusTLSEnergyMeter.slnx --configuration Release
dotnet test libs/ModbusTLSEnergyMeter/ModbusTLSEnergyMeterTests/ModbusTLSEnergyMeterTests.csproj --configuration Release --no-build
dotnet test ModbusTLSEnergyMeterCLITests/ModbusTLSEnergyMeterCLITests.csproj --configuration Release --no-build
bash scripts/smoke-test.sh
```

The library's build runs `npm ci` and `npm run build` in the frontend;
`-p:SkipFrontendBuild=true` reuses the `dist/` there. The frontend's own checks,
in its directory: `npm run typecheck`, `npm run typecheck:test`, `npm test`.

`ci.yml` is the gate: the meter's and the CLI's tests, the frontend, the smoke
test, on Windows and on a debian:13 container. `nightly.yml` runs every test
project of the solution, and builds once more against every submodule's tip.
Tests that go out to the internet carry `LiveDNS`, `External` or
`LiveNetwork`; leave them out offline:
`--filter "TestCategory!=LiveDNS&TestCategory!=External&TestCategory!=LiveNetwork"`.

## Submodules

Twelve, all under `libs/`, side by side, each from its GitHub URL - the CI
checks them out from there.

- **A change to a library is made, committed and pushed in that library first**,
  where its own CI judges it; only then does the gitlink here move. Never pin a
  commit that is not on GitHub. Hermod, WWCP_Node, Styx and the others are
  shared by several programs: do not change them to suit this one alone.
- **Several of them reference each other as siblings** (`..\..\Styx\...`), so a
  newer library can need another submodule here. MetrologicalCBOR.NET,
  COSE.NET, DCC.NET and TOTP.NET came that way.
- **One MetrologicalCBOR.** COSE.NET carries a copy of its own as a nested
  submodule; `Directory.Build.props` points `MetrologicalCBORProject` at
  `libs/MetrologicalCBOR.NET` for every project. Do not build the nested copy.
- A commit that moves gitlinks names each library's new commit, and says what
  the move brings that matters here.

## Ground rules

- **English everywhere** - code, comments, docs, commit messages. Docs and
  comments explain *why*, in plain sentences.
- **Namespace `cloud.charging.open.EnergyMeters.ModbusTLS`**, with `.Signing`,
  `.HTTPAPI`, `.Upstream`, `.CommandLine`, `.Tests`. Nullable enabled; the
  meter's and the CLI's projects build without warnings.
- **Tests**: NUnit with `Assert.That` only, never `ClassicAssert`; NUnit.Analyzers
  is on. Ports come from `TestPorts.Free()` (WWCP_Node_TestKit), never fixed
  ones: several test runs share a machine. A behaviour that changes gets a test
  that was red before the change.
- **A meter is metrology.** A counter may come back low after a hard stop,
  never high. A signed document is never re-signed or altered after the fact.
  Signing key, account and energy changes go into the metrological log book.
- **Secrets stay secret.** No password, private key, API key or session in a
  log line, an exception message, `ToString()` or a test's output. The first
  start writes its password to `first-start.txt` (owner-only), nowhere else.
  `pki/` and `data/` are local and ignored; never commit them.
- **Cryptography as the platforms allow it.** OCMF is not signed with
  secp192r1 (Chargy leaves it unverified). Windows' TLS cannot present P-521
  by default, and .NET cannot hold an Ed448 or ML-DSA private key for TLS: the
  meter keeps such certificates and says why it cannot show them.
- **Standards are read, never copied.** ISO and IEC texts are not quoted at all;
  cite clause numbers and say it in your own words.
- **Dependencies**: no new NuGet packages without a reason in the commit.
  Within-range updates are routine; a major version (TypeScript 7, sass 2,
  webpack-cli 8) is its own change, deliberately made.
- **Line endings**: shell scripts and workflows are LF (`.gitattributes`).
  Everything else follows `core.autocrlf`.
- **Both platforms.** Every change is meant to work on Windows and on Linux;
  a test that cannot run on one says so with an `Assume` or a platform
  attribute, rather than failing.
