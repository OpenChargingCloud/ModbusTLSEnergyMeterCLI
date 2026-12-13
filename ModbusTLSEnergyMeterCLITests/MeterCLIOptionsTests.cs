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

using org.GraphDefined.Vanaheimr.Hermod.SunSpecModbusTLS.Common;

using IPPort = org.GraphDefined.Vanaheimr.Hermod.IPPort;

#endregion

namespace cloud.charging.open.EnergyMeters.ModbusTLS.CLI.Tests
{

    public class MeterCLIOptionsTests
    {

        #region Defaults_MatchDocumentedValues()

        [Test]
        public void Defaults_MatchDocumentedValues()
        {

            var ok = MeterCLIOptions.TryParse([], out var options, out var showHelp, out var error, out var printUsage);

            Assert.Multiple(() => {
                Assert.That(ok,                      Is.True, error);
                Assert.That(showHelp,                Is.False);
                Assert.That(error,                   Is.Null);
                Assert.That(printUsage,              Is.False);
                Assert.That(options!.Port,           Is.EqualTo(Program.DefaultPort));
                Assert.That(options.Address,         Is.EqualTo(IPAddress.Loopback));
                Assert.That(options.AnyAddress,      Is.False);
                Assert.That(options.DeviceName,      Is.EqualTo(Program.DefaultDeviceName));
                Assert.That(options.SerialNumber,    Is.EqualTo(Program.DefaultDeviceName));
                Assert.That(options.PfxPassword,     Is.EqualTo(Program.DemoPfxPassword));
                Assert.That(options.MeterMode,       Is.EqualTo(SunSpecMeterMode.Net));
                Assert.That(options.SelfTestRole,    Is.EqualTo(SunSpecRoles.ReadOnly));
                Assert.That(options.IdleTimeout,     Is.EqualTo(TimeSpan.FromSeconds(300)));
                Assert.That(options.WriteTimeout,    Is.EqualTo(TimeSpan.FromSeconds(30)));
            });

        }

        #endregion

        #region AllCommonSwitches_AreParsedCorrectly()

        [Test]
        public void AllCommonSwitches_AreParsedCorrectly()
        {

            String[] args = [
                "--port",              "5802",
                "--listen",            "192.168.7.20",
                "--http-port",         "8351",
                "--https",
                "--ssh-port",          "28351",
                "--authorize-ssh-key", "root=/etc/meter/you.pub",
                "--pki",               "/var/lib/meter/pki",
                "--regenerate-pki",
                "--name",              "GridMeter7",
                "--hostname",          "meter7.lan",
                "--hostname",          "meter7.example.org",
                "--ip",                "192.168.7.20",
                "--ip",                "::1",
                "--serial",            "SN-007",
                "--meter-mode",        "import",
                "--sim-day",           "60",
                "--idle-timeout",      "120",
                "--write-timeout",     "15",
                "--data",              "/var/lib/meter/data",
                "--config",            "/etc/meter/configuration.json",
                "--log-days",          "0",
                "--verbose"
            ];

            var ok = MeterCLIOptions.TryParse(args, out var options, out var showHelp, out var error, out _);

            Assert.Multiple(() => {
                Assert.That(ok,                         Is.True, error);
                Assert.That(showHelp,                   Is.False);
                Assert.That(options!.Port,              Is.EqualTo(5802));
                Assert.That(options.Address,            Is.EqualTo(IPAddress.Parse("192.168.7.20")));
                Assert.That(options.ListenAddressText,  Is.EqualTo("192.168.7.20"));
                Assert.That(options.HTTPPort,           Is.EqualTo(IPPort.Parse(8351)));
                Assert.That(options.HTTPS,              Is.True);
                Assert.That(options.SSHPort,            Is.EqualTo(IPPort.Parse(28351)));
                Assert.That(options.SSHKeys,            Is.EqualTo(new[] { ("root", "/etc/meter/you.pub") }));
                Assert.That(options.PKIDirectory,       Is.EqualTo("/var/lib/meter/pki"));
                Assert.That(options.RegeneratePKI,      Is.True);
                Assert.That(options.DeviceName,         Is.EqualTo("GridMeter7"));
                Assert.That(options.SerialNumber,       Is.EqualTo("SN-007"));
                Assert.That(options.ExtraDNSNames,      Is.EqualTo(new[] { "meter7.lan", "meter7.example.org" }));
                Assert.That(options.ExtraIPs,           Is.EqualTo(new[] { IPAddress.Parse("192.168.7.20"), IPAddress.IPv6Loopback }));
                Assert.That(options.MeterMode,          Is.EqualTo(SunSpecMeterMode.ImportOnly));
                Assert.That(options.SimulatedDay,       Is.EqualTo(TimeSpan.FromMinutes(60)));
                Assert.That(options.IdleTimeout,        Is.EqualTo(TimeSpan.FromSeconds(120)));
                Assert.That(options.WriteTimeout,       Is.EqualTo(TimeSpan.FromSeconds(15)));
                Assert.That(options.DataPath,           Is.EqualTo("/var/lib/meter/data"));
                Assert.That(options.ConfigFilePath,     Is.EqualTo("/etc/meter/configuration.json"));
                Assert.That(options.LogKeepDays,        Is.EqualTo(0));
                Assert.That(options.Verbose,            Is.True);
            });

        }

        #endregion

        #region OptionalValueSwitches_WorkWithAndWithoutValues()

        [Test]
        public void OptionalValueSwitches_WorkWithAndWithoutValues()
        {

            Assert.Multiple(() => {

                Assert.That(MeterCLIOptions.TryParse(["--selftest", "--port", "5802"], out var a, out _, out var e1, out _), Is.True, e1);
                Assert.That(a!.SelfTest,     Is.True);
                Assert.That(a.SelfTestRole,  Is.EqualTo(SunSpecRoles.ReadOnly));
                Assert.That(a.Port,          Is.EqualTo(5802));

                Assert.That(MeterCLIOptions.TryParse(["--selftest", "NO-ROLE", "--port", "5802"], out var b, out _, out var e2, out _), Is.True, e2);
                Assert.That(b!.SelfTest,     Is.True);
                Assert.That(b.SelfTestRole,  Is.EqualTo("NO-ROLE"));

                Assert.That(MeterCLIOptions.TryParse(["--verify-log"], out var c, out _, out var e3, out _), Is.True, e3);
                Assert.That(c!.VerifyLog,     Is.True);
                Assert.That(c.VerifyLogPath,  Is.Null);

                Assert.That(MeterCLIOptions.TryParse(["--verify-log", "/var/log/meter"], out var d, out _, out var e4, out _), Is.True, e4);
                Assert.That(d!.VerifyLog,     Is.True);
                Assert.That(d.VerifyLogPath,  Is.EqualTo("/var/log/meter"));

            });

        }

        #endregion

        #region HelpSwitch_RequestsUsageWithoutError()

        [TestCase("-h")]
        [TestCase("--help")]
        public void HelpSwitch_RequestsUsageWithoutError(String Switch)
        {

            var ok = MeterCLIOptions.TryParse([Switch], out var options, out var showHelp, out var error, out _);

            Assert.Multiple(() => {
                Assert.That(ok,       Is.False);
                Assert.That(options,  Is.Null);
                Assert.That(showHelp, Is.True);
                Assert.That(error,    Is.Null);
            });

        }

        #endregion

        #region PrintUsage_IncludesSystemdSocketAndConsistentExecutableName()

        [Test]
        public void PrintUsage_IncludesSystemdSocketAndConsistentExecutableName()
        {

            using var writer = new StringWriter();
            MeterCLIOptions.PrintUsage(writer);
            var text = writer.ToString();

            Assert.Multiple(() => {
                Assert.That(text, Does.Contain(Program.ExecutableName));
                Assert.That(text, Does.Contain("--systemd-unit"));
                Assert.That(text, Does.Contain("--systemd-socket"));
                Assert.That(text, Does.Contain("Modbus/TLS"));
            });

        }

        #endregion

        #region ConflictingOrInvalidArguments_AreRejected(...)

        [TestCase(new[] { "--no-ssh", "--ssh-port", "22351" },                  "--no-ssh and --ssh-port")]
        [TestCase(new[] { "--verbose", "--quiet" },                             "--verbose and --quiet")]
        [TestCase(new[] { "--any", "--listen", "127.0.0.1" },                   "--any and --listen")]
        [TestCase(new[] { "--systemd-unit", "--systemd-socket" },               "one at a time")]
        [TestCase(new[] { "--port", "0" },                                      "invalid port number")]
        [TestCase(new[] { "--port", "70000" },                                  "invalid port number")]
        [TestCase(new[] { "--listen", "not-an-ip" },                            "not an IP address")]
        [TestCase(new[] { "--meter-mode", "bogus" },                            "unknown mode")]
        [TestCase(new[] { "--authorize-ssh-key", "missing-equals" },            "<account>=<file>")]
        [TestCase(new[] { "--log-days", "-1" },                                 "invalid number of days")]
        [TestCase(new[] { "--sim-day", "0" },                                   "invalid number of minutes")]
        [TestCase(new[] { "--unknown-flag" },                                   "Unknown argument")]
        public void ConflictingOrInvalidArguments_AreRejected(String[] Arguments,
                                                              String   ExpectedFragment)
        {

            var ok = MeterCLIOptions.TryParse(Arguments, out var options, out var showHelp, out var error, out _);

            Assert.Multiple(() => {
                Assert.That(ok,       Is.False);
                Assert.That(options,  Is.Null);
                Assert.That(showHelp, Is.False);
                Assert.That(error,    Does.Contain(ExpectedFragment));
            });

        }

        #endregion

    }

}
