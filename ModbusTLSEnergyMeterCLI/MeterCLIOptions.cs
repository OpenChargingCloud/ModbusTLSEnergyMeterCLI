/*
 * Copyright (c) 2014-2026 GraphDefined GmbH <achim.friedland@graphdefined.com>
 * This file is part of ModbusTLSEnergyMeterCLI <https://github.com/OpenChargingCloud/ModbusTLSEnergyMeterCLI>
 *
 * Licensed under the Affero GPL license, Version 3.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.gnu.org/licenses/agpl.html
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

#region Usings

using System.Diagnostics.CodeAnalysis;
using System.Net;

using org.GraphDefined.Vanaheimr.Hermod.SunSpecModbusTLS.Common;

using cloud.charging.open.protocols.WWCP.Node;
using cloud.charging.open.protocols.WWCP.Node.CommandLine;
using cloud.charging.open.protocols.WWCP.Node.Configuration;
using cloud.charging.open.protocols.WWCP.Node.SecureShell;
using cloud.charging.open.protocols.WWCP.Node.Systemd;

using cloud.charging.open.EnergyMeters.ModbusTLS;
using cloud.charging.open.EnergyMeters.ModbusTLS.CommandLine;

using IPPort          = org.GraphDefined.Vanaheimr.Hermod.IPPort;
using NodeSystemdUnit = cloud.charging.open.protocols.WWCP.Node.Systemd.SystemdUnit;

#endregion

namespace cloud.charging.open.EnergyMeters.ModbusTLS.CLI
{

    /// <summary>
    /// Parsed and validated command-line options of the Modbus/TLS energy meter CLI.
    /// </summary>
    public sealed class MeterCLIOptions
    {

        #region Properties

        public Int32                                    Port              { get; init; } = Program.DefaultPort;
        public Boolean                                  AnyAddress        { get; init; }
        public String?                                  ListenAddressText { get; init; }
        public IPAddress                                Address           { get; init; } = IPAddress.Loopback;
        public String?                                  PKIDirectory      { get; init; }
        public Boolean                                  RegeneratePKI     { get; init; }
        public String                                   DeviceName        { get; init; } = Program.DefaultDeviceName;
        public IReadOnlyList<String>                    ExtraDNSNames     { get; init; } = [];
        public IReadOnlyList<IPAddress>                 ExtraIPs          { get; init; } = [];
        public String?                                  ServerPfxPath     { get; init; }
        public String                                   PfxPassword       { get; init; } = Program.DemoPfxPassword;
        public String?                                  ClientCAPath      { get; init; }
        public String                                   SerialNumber      { get; init; } = Program.DefaultDeviceName;
        public SunSpecMeterMode                         MeterMode         { get; init; } = SunSpecMeterMode.Net;
        public TimeSpan?                                SimulatedDay      { get; init; }
        public TimeSpan                                 IdleTimeout       { get; init; } = TimeSpan.FromSeconds(300);
        public TimeSpan                                 WriteTimeout      { get; init; } = TimeSpan.FromSeconds(30);
        public IPPort?                                  HTTPPort          { get; init; }
        public Boolean                                  HTTPS             { get; init; }
        public IPPort?                                  SSHPort           { get; init; }
        public Boolean                                  NoSSH             { get; init; }
        public IReadOnlyList<(String Account, String File)> SSHKeys       { get; init; } = [];
        public String?                                  ConfigFilePath    { get; init; }
        public String?                                  DataPath          { get; init; }
        public Int32?                                   LogKeepDays       { get; init; }
        public Boolean                                  VerifyLog         { get; init; }
        public String?                                  VerifyLogPath     { get; init; }
        public Boolean                                  SystemdUnit       { get; init; }
        public Boolean                                  SystemdSocket     { get; init; }
        public Boolean                                  SelfTest          { get; init; }
        public String                                   SelfTestRole      { get; init; } = SunSpecRoles.ReadOnly;
        public Boolean                                  Verbose           { get; init; }
        public Boolean                                  Quiet             { get; init; }

        #endregion


        #region TryParse(Arguments, ...)

        /// <summary>
        /// Parse and validate command-line arguments without touching the file system.
        /// </summary>
        public static Boolean TryParse(String[]                                      Arguments,
                                       [NotNullWhen(true)]  out MeterCLIOptions?     Options,
                                       out Boolean                                   ShowHelp,
                                       out String?                                   Error,
                                       out Boolean                                   PrintUsageOnError)
        {

            Options            = null;
            ShowHelp           = false;
            Error              = null;
            PrintUsageOnError  = false;

            var       port           = Program.DefaultPort;
            var       anyAddress     = false;
            String?   listenAddress  = null;
            String?   pkiDirectory   = null;
            var       regeneratePKI  = false;
            String?   deviceName     = null;
            var       extraDNSNames  = new List<String>();
            var       extraIPs       = new List<IPAddress>();
            String?   serverPfxPath  = null;
            String?   pfxPassword    = null;
            String?   clientCAPath   = null;
            String?   serialNumber   = null;
            var       meterMode      = SunSpecMeterMode.Net;
            TimeSpan? simulatedDay   = null;
            var       idleTimeout    = TimeSpan.FromSeconds(300);
            var       writeTimeout   = TimeSpan.FromSeconds(30);
            IPPort?   httpPort       = null;
            var       https          = false;
            IPPort?   sshPort        = null;
            var       noSSH          = false;
            var       sshKeys        = new List<(String Account, String File)>();
            String?   configFilePath = null;
            String?   dataPath       = null;
            Int32?    logKeepDays    = null;
            var       verifyLog      = false;
            String?   verifyLogPath  = null;
            var       systemdUnit    = false;
            var       systemdSocket  = false;
            var       selfTest       = false;
            var       selfTestRole   = SunSpecRoles.ReadOnly;
            var       verbose        = false;
            var       quiet          = false;

            for (var i = 0; i < Arguments.Length; i++)
            {
                switch (Arguments[i])
                {

                    case "--port":
                        if (i + 1 < Arguments.Length && UInt16.TryParse(Arguments[i + 1], out var parsedPort) && parsedPort > 0)
                        {
                            port = parsedPort;
                            i++;
                        }
                        else
                        {
                            Error = "Missing or invalid port number after --port!";
                            return false;
                        }
                        break;

                    case "--any":
                        anyAddress = true;
                        break;

                    case "--listen":
                        if (!NodeArguments.TryTakeValue(Arguments, ref i, out listenAddress))
                        {
                            Error = "Missing address after --listen!";
                            return false;
                        }
                        break;

                    case "--idle-timeout":
                        if (i + 1 < Arguments.Length && UInt32.TryParse(Arguments[i + 1], out var parsedIdle) && parsedIdle > 0)
                        {
                            idleTimeout = TimeSpan.FromSeconds(parsedIdle);
                            i++;
                        }
                        else
                        {
                            Error = "Missing or invalid number of seconds after --idle-timeout!";
                            return false;
                        }
                        break;

                    case "--write-timeout":
                        if (i + 1 < Arguments.Length && UInt32.TryParse(Arguments[i + 1], out var parsedWrite) && parsedWrite > 0)
                        {
                            writeTimeout = TimeSpan.FromSeconds(parsedWrite);
                            i++;
                        }
                        else
                        {
                            Error = "Missing or invalid number of seconds after --write-timeout!";
                            return false;
                        }
                        break;

                    case "--http-port":
                        if (i + 1 < Arguments.Length && UInt16.TryParse(Arguments[i + 1], out var parsedHTTPPort) && parsedHTTPPort > 0)
                        {
                            httpPort = IPPort.Parse(parsedHTTPPort);
                            i++;
                        }
                        else
                        {
                            Error = "Missing or invalid port number after --http-port!";
                            return false;
                        }
                        break;

                    case "--ssh-port":
                        if (i + 1 < Arguments.Length && UInt16.TryParse(Arguments[i + 1], out var parsedSSHPort) && parsedSSHPort > 0)
                        {
                            sshPort = IPPort.Parse(parsedSSHPort);
                            i++;
                        }
                        else
                        {
                            Error = "Missing or invalid port number after --ssh-port!";
                            return false;
                        }
                        break;

                    case "--no-ssh":
                        noSSH = true;
                        break;

                    case "--authorize-ssh-key":
                        {

                            if (!NodeArguments.TryTakeValue(Arguments, ref i, out var authorize))
                            {
                                Error = "Missing <account>=<file> after --authorize-ssh-key!";
                                return false;
                            }

                            var at = authorize.IndexOf('=');

                            if (at <= 0 || at == authorize.Length - 1 || !AuthorizedKeysStore.IsAccountName(authorize[..at]))
                            {
                                Error = $"--authorize-ssh-key wants <account>=<file>, and '{authorize}' is not that.";
                                return false;
                            }

                            sshKeys.Add((authorize[..at], authorize[(at + 1)..]));

                        }
                        break;

                    case "--config":
                        if (!NodeArguments.TryTakeValue(Arguments, ref i, out configFilePath))
                        {
                            Error = "Missing file after --config!";
                            return false;
                        }
                        break;

                    case "--log-days":
                        if (i + 1 < Arguments.Length && Int32.TryParse(Arguments[i + 1], out var parsedDays) && parsedDays >= 0)
                        {
                            logKeepDays = parsedDays;
                            i++;
                        }
                        else
                        {
                            Error = "Missing or invalid number of days after --log-days!";
                            return false;
                        }
                        break;

                    case "--data":
                        if (!NodeArguments.TryTakeValue(Arguments, ref i, out dataPath))
                        {
                            Error = "Missing directory after --data!";
                            return false;
                        }
                        break;

                    case "--pki":
                        if (!NodeArguments.TryTakeValue(Arguments, ref i, out pkiDirectory))
                        {
                            Error = "Missing directory after --pki!";
                            return false;
                        }
                        break;

                    case "--regenerate-pki":
                        regeneratePKI = true;
                        break;

                    case "--name":
                        if (!NodeArguments.TryTakeValue(Arguments, ref i, out deviceName))
                        {
                            Error = "Missing text after --name!";
                            return false;
                        }
                        break;

                    case "--hostname":
                        if (!NodeArguments.TryTakeValue(Arguments, ref i, out var dnsName))
                        {
                            Error = "Missing name after --hostname!";
                            return false;
                        }
                        extraDNSNames.Add(dnsName);
                        break;

                    case "--ip":
                        if (!NodeArguments.TryTakeValue(Arguments, ref i, out var ipText) ||
                            !IPAddress.TryParse(ipText, out var extraIP))
                        {
                            Error = "Missing or invalid address after --ip!";
                            return false;
                        }
                        extraIPs.Add(extraIP);
                        break;

                    case "--server-pfx":
                        if (!NodeArguments.TryTakeValue(Arguments, ref i, out serverPfxPath))
                        {
                            Error = "Missing file after --server-pfx!";
                            return false;
                        }
                        break;

                    case "--pfx-password":
                        if (!NodeArguments.TryTakeValue(Arguments, ref i, out pfxPassword))
                        {
                            Error = "Missing text after --pfx-password!";
                            return false;
                        }
                        break;

                    case "--client-ca":
                        if (!NodeArguments.TryTakeValue(Arguments, ref i, out clientCAPath))
                        {
                            Error = "Missing file after --client-ca!";
                            return false;
                        }
                        break;

                    case "--serial":
                        if (!NodeArguments.TryTakeValue(Arguments, ref i, out serialNumber))
                        {
                            Error = "Missing text after --serial!";
                            return false;
                        }
                        break;

                    case "--meter-mode":
                        if (!NodeArguments.TryTakeValue(Arguments, ref i, out var modeText) ||
                            !SunSpecMeterModeExtensions.TryParse(modeText, out meterMode))
                        {
                            Error = "Missing or unknown mode after --meter-mode! Expected net, import or export.";
                            return false;
                        }
                        break;

                    case "--sim-day":
                        if (i + 1 < Arguments.Length && UInt32.TryParse(Arguments[i + 1], out var parsedDay) && parsedDay > 0)
                        {
                            simulatedDay = TimeSpan.FromMinutes(parsedDay);
                            i++;
                        }
                        else
                        {
                            Error = "Missing or invalid number of minutes after --sim-day!";
                            return false;
                        }
                        break;

                    case "--https":
                        https = true;
                        break;

                    case "--verify-log":
                        verifyLog = true;
                        if (NodeArguments.TryTakeValue(Arguments, ref i, out var logBook))
                            verifyLogPath = logBook;
                        break;

                    case MeterSystemdUnit.Switch:
                        systemdUnit = true;
                        break;

                    case MeterSystemdUnit.SocketSwitch:
                        systemdSocket = true;
                        break;

                    case "--selftest":
                        selfTest = true;
                        if (NodeArguments.TryTakeValue(Arguments, ref i, out var role))
                            selfTestRole = role;
                        break;

                    case "-v":
                    case "--verbose":
                        verbose = true;
                        break;

                    case "-q":
                    case "--quiet":
                        quiet = true;
                        break;

                    case "-h":
                    case "--help":
                        ShowHelp = true;
                        return false;

                    default:
                        Error             = $"Unknown argument '{Arguments[i]}'!";
                        PrintUsageOnError = true;
                        return false;

                }
            }

            if (noSSH && sshPort is not null)
            {
                Error = "--no-ssh and --ssh-port ask for opposite things!";
                return false;
            }

            if (verbose && quiet)
            {
                Error = "--verbose and --quiet ask for opposite things!";
                return false;
            }

            if (anyAddress && listenAddress is not null)
            {
                Error = "--any and --listen ask for opposite things!";
                return false;
            }

            if (systemdUnit && systemdSocket)
            {
                Error = $"{MeterSystemdUnit.Switch} and {MeterSystemdUnit.SocketSwitch} write a unit each: one at a time!";
                return false;
            }

            IPAddress address;

            if (anyAddress)
                address = IPAddress.Any;

            else if (listenAddress is not null)
            {
                if (!IPAddress.TryParse(listenAddress, out var parsedAddress))
                {
                    Error = $"'{listenAddress}' is not an IP address!";
                    return false;
                }
                address = parsedAddress;
            }

            else
                address = IPAddress.Loopback;

            var resolvedDeviceName   = String.IsNullOrWhiteSpace(deviceName)   ? Program.DefaultDeviceName : deviceName.  Trim();
            var resolvedSerialNumber = String.IsNullOrWhiteSpace(serialNumber) ? resolvedDeviceName        : serialNumber.Trim();

            Options = new MeterCLIOptions {
                          Port              = port,
                          AnyAddress        = anyAddress,
                          ListenAddressText = listenAddress,
                          Address           = address,
                          PKIDirectory      = pkiDirectory,
                          RegeneratePKI     = regeneratePKI,
                          DeviceName        = resolvedDeviceName,
                          ExtraDNSNames     = extraDNSNames,
                          ExtraIPs          = extraIPs,
                          ServerPfxPath     = serverPfxPath,
                          PfxPassword       = pfxPassword ?? Program.DemoPfxPassword,
                          ClientCAPath      = clientCAPath,
                          SerialNumber      = resolvedSerialNumber,
                          MeterMode         = meterMode,
                          SimulatedDay      = simulatedDay,
                          IdleTimeout       = idleTimeout,
                          WriteTimeout      = writeTimeout,
                          HTTPPort          = httpPort,
                          HTTPS             = https,
                          SSHPort           = sshPort,
                          NoSSH             = noSSH,
                          SSHKeys           = sshKeys,
                          ConfigFilePath    = configFilePath,
                          DataPath          = dataPath,
                          LogKeepDays       = logKeepDays,
                          VerifyLog         = verifyLog,
                          VerifyLogPath     = verifyLogPath,
                          SystemdUnit       = systemdUnit,
                          SystemdSocket     = systemdSocket,
                          SelfTest          = selfTest,
                          SelfTestRole      = selfTestRole,
                          Verbose           = verbose,
                          Quiet             = quiet
                      };

            return true;

        }

        #endregion

        #region PrintUsage(Output)

        /// <summary>
        /// What -h shows, laid out as every kind of node lays out its own:
        /// wrapped at <see cref="NodeUsage.Width"/>, and what a switch does
        /// beginning at <see cref="NodeUsage.Column"/>.
        /// </summary>
        public static void PrintUsage(TextWriter Output)
        {

            void Say(IEnumerable<String> Lines)
            {
                foreach (var line in Lines)
                    Output.WriteLine(line);
            }

            void Switch(String Name, String Says)
                => Say(NodeUsage.Switch(Name, Says));

            var below = new String(' ', NodeUsage.Column);

            const String usage = $"Usage: {Program.ExecutableName} ";

            Say(NodeUsage.WrapItems([ "[--port <number>]", "[--any | --listen <address>]",
                                      "[--pki <directory>]", "[--regenerate-pki]",
                                      "[--name <text>]", "[--hostname <name>]", "[--ip <address>]",
                                      "[--server-pfx <file>]", "[--pfx-password <text>]",
                                      "[--client-ca <file>]", "[--serial <text>]",
                                      "[--meter-mode <net|import|export>]", "[--sim-day <minutes>]",
                                      "[--idle-timeout <seconds>]", "[--write-timeout <seconds>]",
                                      "[--http-port <number>]", "[--https]",
                                      "[--ssh-port <number>]", "[--no-ssh]", "[--authorize-ssh-key <account>=<file>]",
                                      "[--config <file>]", "[--data <directory>]",
                                      "[--log-days <number>]",
                                      "[--selftest [<role>]]", "[--verify-log [<directory>]]",
                                      "[--systemd-unit | --systemd-socket]",
                                      "[--verbose | --quiet]" ],
                                    usage,
                                    new String(' ', usage.Length)));
            Output.WriteLine();

            Output.WriteLine("Network:");
            Switch("--port <number>",       $"TCP port to listen on (default: {Program.DefaultPort}, the registered mbaps port)");
            Switch("--any",                  "listen on all addresses instead of 127.0.0.1");
            Switch("--listen <address>",     "listen on one specific address for Modbus/TLS (the web interface and SSH stay on 127.0.0.1)");
            Switch("--idle-timeout <s>",     "drop a connection that asks nothing for this long (default: 300)");
            Switch("--write-timeout <s>",    "drop a connection that stops reading our answers (default: 30)");
            Output.WriteLine();

            Output.WriteLine("Web interface:");
            Switch("--http-port <number>",  $"where people sign in to administer this meter (default: {ModbusTLSEnergyMeter.DefaultHTTPPort})");
            Say(NodeUsage.Wrap("--any applies to this listener as well", below, below));
            Switch("--https",                "serve the web interface over TLS. Its certificate is its own, kept apart from the Modbus/TLS " +
                                             "one: what a charging station checks and what a browser checks come from different places and " +
                                             "are never the same file. At the first start the meter signs one for itself, so that the page " +
                                             "can be reached at all; a browser will say it does not know who signed it, and it is right. Ask " +
                                             "for a proper one on the Web certificate page.");
            Switch("--config <file>",       $"where the name servers, the time servers and the meter in front of which this one stands live " +
                                            $"(default: {WWCPConfigFile.DefaultFileName} " +
                                             "below the repository root)");
            Switch("--data <directory>",     "where the accounts and the log live (default: data/ below the repository root). At the first " +
                                            $"start an administrator, '{ModbusTLSEnergyMeter.DefaultAdminUser}', is made there and its password " +
                                             "is shown once.");
            Switch("--log-days <number>",   $"how many days of the log files are kept (default: {ModbusTLSEnergyMeter.DefaultLogKeepDays}). The " +
                                             "log book beside them - the entries that are evidence: the clock, the certificates, every write " +
                                             "and every refusal - is signed, chained and kept whole. 0 writes neither, and keeps the log in " +
                                             "memory only.");
            Output.WriteLine();

            Output.WriteLine("SSH:");
            Switch("--ssh-port <number>",   $"where the command line is served over SSH (default: " +
                                            $"{SSHSettings.DefaultPortFor(ModbusTLSEnergyMeter.DefaultHTTPPort)}, " +
                                            $"{SSHSettings.DefaultPortOffset} above the web interface's port), on the addresses " +
                                             "the web interface listens on - and the log files over SFTP, unless the configuration " +
                                             "file says \"sftp\": false");
            Switch("--no-ssh",               "do not serve the command line over SSH, nor the log files over SFTP");
            Switch("--authorize-ssh-key <account>=<file>",
                                             "let the account in over SSH with the public key in the file - an OpenSSH .pub, or what " +
                                             "PuTTYgen saves - kept with the account, where the sshKeys command lists, adds and removes " +
                                             "the keys of an account. Options in front of a key, from= and expiry-time= among them, hold " +
                                             "as in OpenSSH's authorized_keys. May be given several times. Whoever signs in is that " +
                                             "account, and may do what its roles let it do on the web interface. Recommended at a first " +
                                            $"start: --authorize-ssh-key {WWCPNode.DefaultAdminUser}=<your key.pub>. Without it, a first " +
                                            $"start makes up a key pair for '{WWCPNode.DefaultAdminUser}' and shows it once, on the " +
                                             "console, beside the password.");
            Output.WriteLine();

            Output.WriteLine("Certificates:");
            Switch("--pki <directory>",      "where the certificates live (default: pki/ below the repository root). A whole PKI - root CA, " +
                                             "two issuing CAs, a meter certificate and one client certificate per SunSpec role - is built " +
                                             "there at the first start.");
            Switch("--regenerate-pki",       "build the PKI again, overwriting what is there. Every client certificate handed out so far " +
                                             "stops working.");
            Switch("--name <text>",         $"common name of the meter certificate (default: {Program.DefaultDeviceName})");
            Switch("--hostname <name>",      "another DNS name for the meter certificate, repeatable. Give the name that clients dial when " +
                                             "the meter is not on their machine.");
            Switch("--ip <address>",         "another IP address for the meter certificate, repeatable");
            Switch("--server-pfx <file>",    "use this PKCS#12 file instead of a generated one");
            Switch("--pfx-password <t>",    $"its password (default: {Program.DemoPfxPassword})");
            Switch("--client-ca <file>",     "the CA that client certificates must chain to");
            Output.WriteLine();

            Output.WriteLine("Meter:");
            Switch("--serial <text>",        "serial number in SunSpec Common Model 1 (default: the --name)");
            Switch("--meter-mode <mode>",    "where this meter sits, and therefore which way energy flows through it (default: net). " +
                                            $"Writable afterwards through register {SunSpecMeterMap.Addr(SunSpecMeterMap.OffMeterMeterMode)} " +
                                             "and on the web page:");

            foreach (var (mode, says) in new[] {
                         ("net",     "at the grid connection point: the simulated site draws at night and feeds back around noon, so " +
                                     "the power is signed and both counters move"),
                         ("import",  "in front of a load, which is what a charging station's meter is: only imported energy"),
                         ("export",  "in front of a generator: only exported energy, and zero at night, because the sun is down")
                     })
            {
                var name = $"{below}  {mode,-6}  ";
                Say(NodeUsage.Wrap(says, name, new String(' ', name.Length)));
            }

            Switch("--sim-day <minutes>",    "how much real time one simulated day takes (default: 1440, a real day). Compressing it runs " +
                                             "the load and the sun faster so that a whole day can be watched over a coffee; the energy " +
                                             "counters still count real seconds.");
            Output.WriteLine();

            Output.WriteLine("Checking:");
            Switch("--verify-log [<dir>]",   "do not serve: walk the log book on disk, check every line against the chain and the " +
                                             "signature, and say what it found. In the directory given, or where the meter writes " +
                                             "it: logs/ below --data, or the directory systemd made for the service's logs");
            Switch("--selftest [<role>]",    "do not serve: connect to a meter that is already running, read its registers and print " +
                                            $"them. Role defaults to {SunSpecRoles.ReadOnly}.");
            Output.WriteLine();

            Output.WriteLine("Log:");
            Switch("-v, --verbose",          "write every entry, down to the debug ones");
            Switch("-q, --quiet",            "write only warnings and worse");
            Output.WriteLine();

            Output.WriteLine("systemd:");
            Switch(MeterSystemdUnit.Switch,  "write a systemd unit that starts this meter with the rest of this command line, instead " +
                                             "of starting it: Type=notify, a user of its own, what it keeps in /var/lib/" +
                                            $"{NodeSystemdUnit.NameOf(MeterSystemdUnit.Usage)}, its log files and its log book in " +
                                            $"/var/log/{NodeSystemdUnit.NameOf(MeterSystemdUnit.Usage)}, and the capability to bind a " +
                                            $"port below 1024 where one of its ports is - {Program.DefaultPort} is. Started by systemd there " +
                                             "is no prompt; the command line is served over SSH alone.");
            Switch(MeterSystemdUnit.SocketSwitch, "write the .socket unit beside it instead of starting the meter: its ports - Modbus/TLS, the " +
                                            "web interface, SSH and, where the configuration file of the service (--config, or the one in its " +
                                            "state directory) switches it on, the WebSocket server of what reads the meter - held by systemd " +
                                            "and handed over when it starts the meter (socket " +
                                            "activation). They are open before the meter is and stay open while it restarts, and " +
                                           $"{Program.DefaultPort} wants no capability then.");
            Output.WriteLine();

            Say(NodeUsage.Wrap($"On Linux port {Program.DefaultPort} is privileged: either start this as root, or allow the binary to bind " +
                                "low ports once with setcap, or pick a port above 1024 with --port - or run it as the systemd " +
                               $"service {MeterSystemdUnit.Switch} writes, which may, with the port held by systemd as {MeterSystemdUnit.SocketSwitch} writes it.", "", ""));
            Output.WriteLine();

            Say(NodeUsage.Wrap("Once it is up, the console is a prompt: 'help' lists what can be typed there, Tab completes it, " +
                               "and 'quit' or Ctrl+C stops the meter. Started where there is no terminal - from a script, under a " +
                               "service manager, in CI, or with the output going into a file - there is no prompt and it simply " +
                               "runs.", "", ""));

        }

        #endregion

    }

}
