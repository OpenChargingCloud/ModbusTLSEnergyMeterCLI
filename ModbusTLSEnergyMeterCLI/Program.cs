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

using System.Net;

using org.GraphDefined.Vanaheimr.Hermod.SunSpecModbusTLS.Common;
using org.GraphDefined.Vanaheimr.Hermod.SunSpecModbusTLS.PKI;

using cloud.charging.open.protocols.WWCP.Node;
using cloud.charging.open.protocols.WWCP.Node.Logging;
using cloud.charging.open.protocols.WWCP.Node.CommandLine;
using cloud.charging.open.protocols.WWCP.Node.Configuration;
using cloud.charging.open.protocols.WWCP.Node.SecureShell;
using cloud.charging.open.protocols.WWCP.Node.Systemd;

using cloud.charging.open.EnergyMeters.ModbusTLS;
using cloud.charging.open.EnergyMeters.ModbusTLS.Certificates;
using cloud.charging.open.EnergyMeters.ModbusTLS.CommandLine;

using HermodIP    = org.GraphDefined.Vanaheimr.Hermod.IPAddress;
using IPv4Address = org.GraphDefined.Vanaheimr.Hermod.IPv4Address;
using IPPort      = org.GraphDefined.Vanaheimr.Hermod.IPPort;

#endregion

namespace cloud.charging.open.EnergyMeters.ModbusTLS.CLI
{

    /// <summary>
    /// One simulated SunSpec energy meter, speaking Modbus/TLS, with a prompt,
    /// until 'quit', Ctrl+C or SIGTERM.
    /// </summary>
    public class Program
    {

        #region Data

        /// <summary>
        /// The published binary name shown in usage and banner hints.
        /// </summary>
        public const  String  ExecutableName         = "cloud.charging.open.EnergyMeters.ModbusTLS.CLI";

        /// <summary>
        /// The port IANA registered for Modbus/TLS ("mbaps").
        /// </summary>
        public const  Int32   DefaultPort            = 802;

        /// <summary>
        /// The password of every PKCS#12 file that the built-in PKI writes.
        /// </summary>
        /// <remarks>
        /// These certificates are for a simulator. The password is in the source
        /// of the generator, it is in this file, and it is printed at every
        /// start - it protects nothing and is not meant to.
        /// </remarks>
        public const  String  DemoPfxPassword        = "demo";

        /// <summary>
        /// The common name of the meter certificate, unless asked otherwise.
        /// </summary>
        public const  String  DefaultDeviceName      = "EnergyMeter01";

        private const String  ServerPfxFileName      = "server.pfx";
        private const String  ClientsCACertFileName  = "issuing-clients-ca.crt";

        #endregion


        public static async Task<Int32> Main(String[] Arguments)
        {

            Console.OutputEncoding = System.Text.Encoding.UTF8;

            #region Arguments

            if (!MeterCLIOptions.TryParse(Arguments, out var options, out var showHelp, out var parseError, out var printUsageOnError))
            {

                if (showHelp)
                {
                    MeterCLIOptions.PrintUsage(Console.Out);
                    return 0;
                }

                NodeProgram.Say(Console.Error, parseError ?? "Invalid arguments.");

                if (printUsageOnError)
                    MeterCLIOptions.PrintUsage(Console.Out);

                return 2;

            }

            // The files of --authorize-ssh-key are read here - but not for a
            // systemd unit, whose files are on the machine it is for.
            if (!options.SystemdUnit && !options.SystemdSocket)
            {
                foreach (var (_, file) in options.SSHKeys)
                {
                    if (!AuthorizedKeysStore.TryReadFile(file, out _, out var refused))
                    {
                        NodeProgram.Say(Console.Error, $"--authorize-ssh-key: {refused}");
                        return 2;
                    }
                }
            }

            // --systemd-unit: the unit, for the machine it is for - which is
            // rarely this one, so nothing here is looked at, nor built.
            if (options.SystemdUnit)
            {
                Console.Out.Write(MeterSystemdUnit.Of(Arguments, IPPort.Parse(options.Port), options.HTTPPort, options.SSHPort, options.NoSSH,
                                                      [ options.DataPath, options.PKIDirectory, MeterSystemdUnit.DirectoryOf(options.ConfigFilePath) ]));
                return 0;
            }

            // --systemd-socket: the ports of that unit, held by systemd and
            // handed over when it starts the meter - 802 then wants no
            // capability of the service, and stays open while it restarts.
            if (options.SystemdSocket)
            {

                // The port of what reads the meter is the configuration file's:
                // the one the service is started with, read as it reads it.
                var serviceConfig = MeterSystemdUnit.ConfigFileOf(options.ConfigFilePath);

                if (!ModbusTLSEnergyMeter.TryReadMeterReaderServer(new WWCPConfigFile(serviceConfig), out var meterReaders, out var refused))
                {
                    NodeProgram.Say(Console.Error, $"{MeterSystemdUnit.SocketSwitch}: {refused}");
                    return 2;
                }

                Console.Error.WriteLine(MeterSystemdUnit.MeterReadersListenOf(meterReaders) is String readersOn
                                            ? $"The WebSocket server of what reads the meter, switched on in '{serviceConfig}': {readersOn}."
                                            : File.Exists(serviceConfig)
                                                  ? $"'{serviceConfig}' switches no WebSocket server of what reads the meter on: its port is not held."
                                                  : $"There is no '{serviceConfig}' yet, so no WebSocket server of what reads the meter: its port is not held.");

                Console.Out.Write(MeterSystemdUnit.SocketOf(IPPort.Parse(options.Port), options.HTTPPort, options.SSHPort, options.NoSSH, options.AnyAddress,
                                                            options.ListenAddressText is null ? null : options.Address,
                                                            meterReaders));
                return 0;

            }

            #endregion

            // Where the PKI, the data and the configuration go unless told
            // otherwise: below the directory holding ModbusTLSEnergyMeter.slnx,
            // so that the certificates do not end up in bin/ - where the next
            // "dotnet clean" would take the meter's identity with it.
            var root = NodeProgram.RepositoryRoot("ModbusTLSEnergyMeter.slnx");

            // The log files and the log book: below the data, unless systemd
            // made a directory for the service's logs and --data does not say
            // where the data is.
            var logPath = options.DataPath is null ? SystemdEnvironment.Current.LogsDirectory : null;

            #region --verify-log: check the log instead of serving

            // Before the PKI: the log book needs no certificate, and checked by
            // hand - on a machine where the meter runs as a service, in a
            // directory of no meter's - a first start's PKI would be built in
            // the current directory for nothing.
            if (options.VerifyLog)
                return VerifyLog(options.VerifyLogPath
                                     ?? logPath
                                     ?? Path.Combine(options.DataPath ?? Path.Combine(root, "data"), ModbusTLSEnergyMeter.LogDirectoryName),
                                 options.Verbose);

            #endregion

            #region The PKI, built at the first start

            var pkiDir     = Path.GetFullPath(options.PKIDirectory ?? Path.Combine(root, "pki"));
            var serverPfx  = options.ServerPfxPath ?? Path.Combine(pkiDir, ServerPfxFileName);
            var clientsCA  = options.ClientCAPath  ?? Path.Combine(pkiDir, ClientsCACertFileName);

            // Certificates from elsewhere are the operator's business: we
            // neither build over them nor claim they came from here.
            var ownPKI     = options.ServerPfxPath is null && options.ClientCAPath is null;

            if (ownPKI && (options.RegeneratePKI || !File.Exists(serverPfx) || !File.Exists(clientsCA)))
            {
                try
                {

                    Console.WriteLine(options.RegeneratePKI
                                          ? $"Building the PKI again in {pkiDir} ..."
                                          : $"No certificates in {pkiDir} yet, building a PKI ...");
                    Console.WriteLine();

                    await new ModbusPKI().BuildPKI(
                              pkiDir,
                              options.DeviceName,
                              options.ExtraDNSNames,
                              options.ExtraIPs
                          );

                    Console.WriteLine();

                }
                catch (Exception e)
                {

                    Console.Error.WriteLine($"The PKI could not be built: {e.Message}");

                    if (options.Verbose)
                        Console.Error.WriteLine(e);

                    return 1;

                }
            }

            else if (options.ExtraDNSNames.Count > 0 || options.ExtraIPs.Count > 0)
            {
                Console.WriteLine(ownPKI
                                      ? "Note: --hostname and --ip only reach a certificate while it is being built, " +
                                        "and these already exist. Add --regenerate-pki to build them again."
                                      : "Note: --hostname and --ip are ignored when external certificates (--server-pfx / --client-ca) are used.");
            }

            // The PKI holds the keys of its CAs: whoever reads them issues
            // themselves a client of any role. At every start, so that one an
            // older version left open to everybody is taken in as well.
            if (ownPKI)
                BootstrapPKI.KeepToItsOwner(pkiDir, problem => Console.Error.WriteLine($"Note: {problem}"));

            foreach (var (what, path) in new[] { ("meter certificate", serverPfx),
                                                 ("client CA",         clientsCA) })
            {
                if (!File.Exists(path))
                {
                    Console.Error.WriteLine($"The {what} '{path}' does not exist!");
                    return 1;
                }
            }

            #endregion

            #region --selftest: be a client instead of a meter

            if (options.SelfTest)
                return await SelfTest.RunAsync(
                                 options.Address.Equals(IPAddress.Any) ? IPAddress.Loopback : options.Address,
                                 options.Port,
                                 options.SelfTestRole,
                                 pkiDir,
                                 options.PfxPassword,
                                 options.Verbose
                             );

            #endregion

            #region The meter and its Modbus/TLS frontend

            ModbusTLSEnergyMeter energyMeter;

            try
            {
                energyMeter = new ModbusTLSEnergyMeter(
                                  SerialNumber:       options.SerialNumber,
                                  ServerPfxPath:      serverPfx,
                                  ServerPfxPassword:  options.PfxPassword,
                                  ClientCACertPath:   clientsCA,
                                  ListenAddress:      options.Address,
                                  ListenPort:         IPPort.Parse(options.Port),
                                  IdleTimeout:        options.IdleTimeout,
                                  WriteTimeout:       options.WriteTimeout,
                                  MeterMode:          options.MeterMode,
                                  SimulatedDayLength: options.SimulatedDay,

                                  HTTPHostname:       options.AnyAddress
                                                          ? HermodIP.Any
                                                          : new HermodIP(IPv4Address.Localhost),
                                  HTTPPort:           options.HTTPPort,
                                  HTTPS:              options.HTTPS,
                                  DataPath:           options.DataPath       ?? Path.Combine(root, "data"),
                                  LogKeepDays:        options.LogKeepDays,
                                  ConfigFile:         new WWCPConfigFile(
                                                          options.ConfigFilePath ?? Path.Combine(root, WWCPConfigFile.DefaultFileName)
                                                      ),

                                  ConsoleLogLevel:    options.Verbose ? LogLevel.Debug
                                                          : options.Quiet ? LogLevel.Warning
                                                                          : LogLevel.Info,

                                  // On unless a switch or the file says otherwise,
                                  // as on every kind of node - and, unlike most,
                                  // its log files over SFTP with it, unless the
                                  // file says "sftp": false.
                                  SSH:                new SSHSettings(Enabled:        options.NoSSH ? false : options.SSHPort is not null ? true : null,
                                                                      Port:           options.SSHPort,
                                                                      OnByDefault:    true,
                                                                      Authorize:      options.SSHKeys,
                                                                      SftpByDefault:  true),
                                  LogPath:            logPath
                              );
            }
            catch (Exception e)
            {
                return NodeProgram.CouldNotBeSetUp(ModbusTLSEnergyMeter.MeterKind, e, options.Verbose);
            }

            await using (energyMeter)
            {

                // A start that fails is the node's to explain: a port the meter
                // could not have, named by the switch that moves it, anything
                // else in one line - and the password of a first start's
                // account, which is made before the ports are opened.
                if (await energyMeter.Started(options.Verbose, SwitchOf: SwitchOf) is Int32 notStarted)
                    return notStarted;

                PrintBanner(energyMeter, pkiDir, options.PfxPassword, ownPKI);

                #region The command line, until 'quit', Ctrl+C or SIGTERM

                // The node's command line: a prompt where somebody can type,
                // nothing but waiting where nobody can - started from a script,
                // a service manager or CI - and the log and the prompt sharing
                // one screen. Its end is 'quit', Ctrl+C or SIGTERM, and the end
                // of the Modbus/TLS frontend as well, which is what this waited
                // for before there was a prompt: a meter whose frontend has
                // stopped is not kept up by somebody typing.
                await new MeterCLI(energyMeter).RunUntilStopped(energyMeter.RunTask);

                #endregion

                Console.WriteLine();
                Console.WriteLine("Stopping ...");

                try
                {
                    await energyMeter.Stop();
                }
                catch (Exception e)
                {
                    Console.Error.WriteLine($"The meter stopped with an error: {e.Message}");
                    return 1;
                }

            }

            #endregion

            return 0;

        }


        #region (internal static) VerifyLog(LogBookPath, Verbose = false)

        /// <summary>
        /// Walk the log book on disk and say whether it still leads to where it
        /// says it does, without starting a meter.
        /// </summary>
        /// <remarks>
        /// Without starting one on purpose: the question is asked of a meter
        /// that is running somewhere else, or of a directory copied off one,
        /// and starting a second meter on the same files would append to the
        /// very log being checked.
        /// </remarks>
        internal static Int32 VerifyLog(String   LogBookPath,
                                        Boolean  Verbose   = false)
        {

            var path = Path.GetFullPath(LogBookPath);

            if (!Directory.Exists(path))
            {
                Console.Error.WriteLine($"There is no log book in '{path}'.");
                return 2;
            }

            try
            {

                // The files the meter writes its log book to, and none of the log
                // files beside them: those are for reading, and are not signed.
                using var store   = new SignedLog(path, ModbusTLSEnergyMeter.MeterKind.LogFilePrefix);
                var       result  = store.Verify();

                Console.WriteLine();
                Console.WriteLine($"  log book       {path}");
                Console.WriteLine($"  signing key    {result.KeyId}");
                Console.WriteLine($"  entries        {result.Entries}");
                Console.WriteLine($"  head           {result.Head}");
                Console.WriteLine();

                foreach (var file in result.Files)
                    Console.WriteLine($"    {file.Name.PadRight(28)}{file.Entries,7} {(file.IsIntact ? "intact" : "BROKEN: " + file.Problem)}");

                Console.WriteLine();

                if (result.IsIntact)
                {
                    Console.WriteLine("  Every line matches its own hash, follows the line before it, and is signed");
                    Console.WriteLine("  by this key.");
                    Console.WriteLine();
                    Console.WriteLine("  That says the files were not edited by anybody who lacked the key - which");
                    Console.WriteLine("  sits beside them. Compare the head above against a copy kept elsewhere to");
                    Console.WriteLine("  find out whether the log was replaced wholesale.");
                    return 0;
                }

                Console.Error.WriteLine($"  The log book is broken: {result.FirstProblem}");
                return 1;

            }
            catch (Exception e)
            {

                Console.Error.WriteLine($"The log book in '{path}' could not be checked: {e.Message}");

                if (Verbose)
                    Console.Error.WriteLine(e);

                return 1;

            }

        }

        #endregion

        #region (internal static) SwitchOf(Problem)

        /// <summary>
        /// The switch that moves a port of the meter's it could not have: --port
        /// the Modbus/TLS frontend's, --http-port the web interface's.
        /// </summary>
        internal static String SwitchOf(PortUnavailableException Problem)

            => Problem.Whose == ModbusTLSEnergyMeter.ModbusTLSPort ? "--port"
             : Problem.Whose == NodePort.SSH                       ? "--ssh-port"
             :                                                       "--http-port";

        #endregion

        #region (private static) PrintBanner       (...)

        /// <summary>
        /// What somebody who just started this needs to know.
        /// </summary>
        private static void PrintBanner(ModbusTLSEnergyMeter  Meter,
                                        String                PKIDirectory,
                                        String                PfxPassword,
                                        Boolean               OwnPKI)
        {

            var firstRegister = Meter.Device.BaseAddress;
            var lastRegister  = (UInt16) (Meter.Device.BaseAddress + Meter.Device.RegisterCount - 1);

            Console.WriteLine();
            Console.WriteLine($"  listening      {Meter.ListenAddress}:{Meter.ListenPort}  (mbaps - TLS only, mutual authentication)");
            Console.WriteLine($"  device         {Meter.Device.DisplayName}");
            Console.WriteLine($"  simulating     {Meter.Device.Mode.Description()}" +
                              (Meter.Device.SimulatedDayLength == TimeSpan.FromDays(1)
                                   ? ""
                                   : $", a day every {Meter.Device.SimulatedDayLength.TotalMinutes:F0} min"));
            Console.WriteLine($"  registers      {firstRegister} - {lastRegister}  (SunSpec Common Model 1 + Meter Model 213)");
            Console.WriteLine($"  meter cert     {Meter.MeterCertificate.Subject}");
            Console.WriteLine($"                 valid until {Meter.MeterCertificate.NotAfter:yyyy-MM-dd}" +
                              (MeterListeners.NextFor(Meter.Certificates, MeterListeners.Modbus, Meter.TimeProvider.GetUtcNow()) is { } nextModbus
                                   ? $", then the newer one from {nextModbus.NotBefore.UtcDateTime:yyyy-MM-dd HH:mm}"
                                   : "") +
                              $" ({Meter.ModbusCertificates.Candidates.Count} valid for Modbus/TLS in the store)");
            Console.WriteLine($"  accepted CAs   {String.Join(", ", Meter.ClientRoots.Usable.Select(root => root.Label))}");
            Console.WriteLine($"  certificates   {PKIDirectory}");
            Console.WriteLine();
            Console.WriteLine($"  web interface  {Meter.WebInterfaceURL}" +
                              (Meter.HTTPS
                                   ? $"  (TLS, {Meter.WebCertificates.Current?.Certificate.Subject ?? "no certificate"})"
                                   : "  (plain HTTP)"));
            Console.WriteLine($"  sign in        POST {Meter.WebInterfaceURL}{ModbusTLSEnergyMeter.ExtAPIPath.ToString().Trim('/')}/auth/login");
            Console.WriteLine($"  JSON API       {Meter.APIURL}v1/status");
            Console.WriteLine($"  event stream   {Meter.APIURL}v1/events");
            Console.WriteLine($"  accounts       {Meter.ExtAPI.Users.Count()} in {Path.TrimEndingDirectorySeparator(Path.GetFullPath(Meter.AccountsPath))}");
            Console.WriteLine($"  log files      {(Meter.LogPath is not null ? $"{Meter.LogPath}, kept {Meter.LogKeepDays} days" : "none - the log is in memory only (--log-days 0)")}");
            Console.WriteLine($"  log book       {(Meter.MetrologicalLog is not null ? $"{Meter.MetrologicalLog.Path}, kept whole, signed by {Meter.MetrologicalLog.Signer.KeyId}" : "none")}");
            Console.WriteLine($"  configuration  {Meter.ConfigFile.Path}");

            #region What this binary was built from

            foreach (var line in Meter.BuiltFrom.BannerLines())
                Console.WriteLine(line);

            #endregion

            #region The name servers

            var nameServers = Meter.DNSEnabled
                                  ? Meter.DNSClient.DNSServers.Select(NodeBanner.NameServer).ToArray()
                                  : [ "switched off" ];

            Console.WriteLine($"  name servers   {nameServers.FirstOrDefault()}");

            foreach (var nameServer in nameServers.Skip(1))
                Console.WriteLine($"                 {nameServer}");

            #endregion

            #region The time servers

            var bands = Meter.TimeSources.Bands();
            var asked = bands.SelectMany(band => band).ToArray();

            if (asked.Length <= 1)
                Console.WriteLine($"  time server    {(asked.Length == 1 ? asked[0].Hostname.Trimmed : "none switched on")}{(Meter.NTSEnabled ? $", checked every {Meter.TimeCheckEvery.TotalMinutes:F0} min" : " (switched off)")}");

            else
            {

                for (var i = 0; i < bands.Count; i++)
                {

                    const String column = "                 ";

                    var items     = bands[i].Select(source => source.Hostname.Trimmed).ToArray();
                    var priority  = bands.Count > 1 ? $"   (priority {bands[i][0].Priority})" : "";

                    for (var n = 0; n < items.Length - 1; n++)
                        items[n] += ",";

                    var ownLine   = priority.Length > 0 && (items[^1] + priority).Length > NodeUsage.Width - column.Length;

                    if (!ownLine)
                        items[^1] += priority;

                    foreach (var line in NodeUsage.WrapItems(items, i == 0 ? "  time servers   " : column, column))
                        Console.WriteLine(line);

                    if (ownLine)
                        Console.WriteLine(column + priority.TrimStart());

                }

                Console.WriteLine($"                 at least {Meter.TimeSources.MinServers} of them must answer" +
                                  (Meter.NTSEnabled ? $", checked every {Meter.TimeCheckEvery.TotalMinutes:F0} min" : " - and NTS is switched off"));

            }

            #endregion

            if (OwnPKI)
            {

                Console.WriteLine();
                Console.WriteLine($"  A client needs one of these, and the PKCS#12 password of all of them is '{PfxPassword}':");
                Console.WriteLine();

                foreach (var role in SunSpecRoles.AllMandatory)
                    Console.WriteLine($"    client-{role}.pfx".PadRight(52) + RightsOf(role));

                Console.WriteLine("    client-NO-ROLE.pfx".PadRight(52) + "refused - for testing that the policy holds");
                Console.WriteLine();
                Console.WriteLine($"  Read this meter yourself with:  {ExecutableName} --selftest --port {Meter.ListenPort}");

            }

            // The node's box, which a first start that failed at its port shows
            // as well: the account was made before the ports were opened.
            foreach (var line in Meter.FirstStartBox())
                Console.WriteLine(line);

            Console.WriteLine();

        }

        #endregion

        #region (private static) RightsOf          (Role)

        private static String RightsOf(String Role)

            => Role switch {
                   SunSpecRoles.ReadOnly              => "read everything, write nothing",
                   SunSpecRoles.GridService           => "and write the commanded registers",
                   SunSpecRoles.NetworkAdministrator  => "and write the protected registers",
                   SunSpecRoles.SuperAdministrator    => "and write everything",
                   _                                  => ""
               };

        #endregion

    }

}
