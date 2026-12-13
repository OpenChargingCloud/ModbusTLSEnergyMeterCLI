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

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Hermod;
using org.GraphDefined.Vanaheimr.Hermod.SunSpecModbusTLS.Common;
using org.GraphDefined.Vanaheimr.Hermod.SunSpecModbusTLS.PKI;

using cloud.charging.open.protocols.WWCP.Node.Configuration;
using cloud.charging.open.protocols.WWCP.Node.Logging;
using cloud.charging.open.protocols.WWCP.Node.TestKit;

using NetIPAddress = System.Net.IPAddress;

#endregion

namespace cloud.charging.open.EnergyMeters.ModbusTLS.CLI.Tests
{

    public class VerifyLogAndSelfTestTests
    {

        #region Data

        private String? workingDirectory;

        #endregion

        #region Setup / TearDown

        [SetUp]
        public void Setup()
        {

            workingDirectory = Path.Combine(
                                   Path.GetTempPath(),
                                   "ModbusTLSEnergyMeterCLITests",
                                   Guid.NewGuid().ToString("N")
                               );

            Directory.CreateDirectory(workingDirectory);

        }

        [TearDown]
        public void TearDown()
        {

            if (workingDirectory is not null && Directory.Exists(workingDirectory))
            {
                try { Directory.Delete(workingDirectory, recursive: true); }
                catch { /* temporary directory cleanup is best-effort */ }
            }

        }

        #endregion


        #region VerifyLog_MissingDirectory_ReturnsExitCode2()

        [Test]
        public void VerifyLog_MissingDirectory_ReturnsExitCode2()
        {

            var missing = Path.Combine(workingDirectory!, "does-not-exist");

            Assert.That(Program.VerifyLog(missing), Is.EqualTo(2));

        }

        #endregion

        #region VerifyLog_IntactAndTamperedLogBook_ReturnsExpectedExitCodes()

        [Test]
        public void VerifyLog_IntactAndTamperedLogBook_ReturnsExpectedExitCodes()
        {

            var logs = Path.Combine(workingDirectory!, "logs");

            using (var signed = new SignedLog(logs, ModbusTLSEnergyMeter.MeterKind.LogFilePrefix))
            {
                signed.Append(new LogEntry(1, DateTimeOffset.UtcNow, LogLevel.Notice, [ "meter" ], "meter started"));
                signed.Append(new LogEntry(2, DateTimeOffset.UtcNow, LogLevel.Notice, [ "meter" ], "mode changed"));
            }

            Assert.That(Program.VerifyLog(logs), Is.EqualTo(0), "an intact log book must pass verification");

            // Tamper with one entry in the day file.
            var dayFile = Directory.GetFiles(logs, "meter-*.jsonl").Single();
            var content = File.ReadAllText(dayFile);
            File.WriteAllText(dayFile, content.Replace("mode changed", "mode forged"));

            Assert.That(Program.VerifyLog(logs), Is.EqualTo(1), "a tampered log book must fail verification");

        }

        #endregion

        #region VerifyLog_CorruptSigningKey_ReturnsExitCode1InsteadOfThrowing()

        [Test]
        public void VerifyLog_CorruptSigningKey_ReturnsExitCode1InsteadOfThrowing()
        {

            var logs = Path.Combine(workingDirectory!, "broken-logs");
            Directory.CreateDirectory(logs);
            File.WriteAllText(Path.Combine(logs, "signing-key.pem"), "not a valid pem key");

            var exitCode = -1;
            Assert.DoesNotThrow(() => exitCode = Program.VerifyLog(logs));
            Assert.That(exitCode, Is.EqualTo(1));

        }

        #endregion

        #region SelfTest_MissingPKIFiles_ReturnsExitCode2()

        [Test]
        public async Task SelfTest_MissingPKIFiles_ReturnsExitCode2()
        {

            var emptyPKI = Path.Combine(workingDirectory!, "empty-pki");
            Directory.CreateDirectory(emptyPKI);

            var exitCode = await SelfTest.RunAsync(NetIPAddress.Loopback, 5802, SunSpecRoles.ReadOnly, emptyPKI, Program.DemoPfxPassword, Verbose: false);

            Assert.That(exitCode, Is.EqualTo(2));

        }

        #endregion

        #region SelfTest_EndToEnd_ReadsWithValidRoleAndRefusesNoRole()

        [Test]
        public async Task SelfTest_EndToEnd_ReadsWithValidRoleAndRefusesNoRole()
        {

            var pkiDir = Path.Combine(workingDirectory!, "pki");
            await new ModbusPKI().BuildPKI(pkiDir);

            await using var meter = await TestPorts.StartedOnFreshPorts(() =>
                                        new ModbusTLSEnergyMeter(
                                            SerialNumber:       "cli-selftest-001",
                                            ServerPfxPath:      Path.Combine(pkiDir, "server.pfx"),
                                            ServerPfxPassword:  Program.DemoPfxPassword,
                                            ClientCACertPath:   Path.Combine(pkiDir, "issuing-clients-ca.crt"),
                                            ListenAddress:      NetIPAddress.Loopback,
                                            ListenPort:         TestPorts.Free(),
                                            HTTPHostname:       IPv4Address.Localhost,
                                            HTTPPort:           TestPorts.Free(),
                                            DataPath:           Path.Combine(workingDirectory!, "data"),
                                            ConfigFile:         new WWCPConfigFile(Path.Combine(workingDirectory!, "configuration.json")),
                                            LogKeepDays:        0,
                                            LogToConsole:       false,
                                            BridgeDebugLog:     false
                                        ));

            var readOnlyExit = await SelfTest.RunAsync(NetIPAddress.Loopback, meter.ListenPort.ToUInt16(), SunSpecRoles.ReadOnly, pkiDir, Program.DemoPfxPassword, Verbose: true);
            var noRoleExit   = await SelfTest.RunAsync(NetIPAddress.Loopback, meter.ListenPort.ToUInt16(), "NO-ROLE",             pkiDir, Program.DemoPfxPassword, Verbose: true);

            Assert.Multiple(() => {
                Assert.That(readOnlyExit, Is.EqualTo(0), "ReadOnlySunSpec should read the running meter");
                Assert.That(noRoleExit,   Is.EqualTo(0), "NO-ROLE should be refused by the meter (which is a passing selftest)");
            });

        }

        #endregion

    }

}
