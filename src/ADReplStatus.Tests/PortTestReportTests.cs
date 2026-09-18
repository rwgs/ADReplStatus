using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADReplStatus.Tests
{
    [TestClass]
    public class PortTestReportTests
    {
        private static readonly DateTime StartedAt = new DateTime(2025, 1, 2, 13, 14, 15);

        private static PortTestResult Result(string protocol, string shortName, int port, PortTestStatus status, string detail)
        {
            return new PortTestResult
            {
                Protocol = protocol,
                ShortProtocol = shortName,
                Port = port,
                Status = status,
                Detail = detail,
                ElapsedMs = 12
            };
        }

        [TestMethod]
        public void Format_ListsFailedPortsAlongsideSuccessfulOnes()
        {
            var results = new List<PortTestResult>
            {
                Result("LDAP", "LDAP", 389, PortTestStatus.Open, "10.0.0.5:5000 -> 10.0.0.1:389"),
                Result("LDAP SSL", "LDAP SSL", 636, PortTestStatus.TimedOut, "No response within 5000 ms")
            };

            string report = PortTestReport.Format("dc01.contoso.com", results, 5000, StartedAt);

            StringAssert.Contains(report, "389");
            StringAssert.Contains(report, "636");
            StringAssert.Contains(report, "OPEN");
            StringAssert.Contains(report, "TIMED OUT");
        }

        [TestMethod]
        public void Format_IncludesTheFailureReasonForEveryFailedPort()
        {
            var results = new List<PortTestResult>
            {
                Result("Kerberos authentication", "Kerberos", 88, PortTestStatus.Refused, "target machine actively refused it")
            };

            string report = PortTestReport.Format("dc01", results, 5000, StartedAt);

            StringAssert.Contains(report, "REFUSED");
            StringAssert.Contains(report, "target machine actively refused it");
        }

        [TestMethod]
        public void Format_CountsReachableAndFailedPorts()
        {
            var results = new List<PortTestResult>
            {
                Result("LDAP", "LDAP", 389, PortTestStatus.Open, "ok"),
                Result("LDAP SSL", "LDAP SSL", 636, PortTestStatus.TimedOut, "timeout"),
                Result("DNS", "DNS", 53, PortTestStatus.Failed, "failed")
            };

            string report = PortTestReport.Format("dc01", results, 5000, StartedAt);

            StringAssert.Contains(report, "Summary: 1 of 3 reachable, 2 failed.");
        }

        [TestMethod]
        public void Format_AlignsTableColumnsAtAFixedWidth()
        {
            var results = new List<PortTestResult>
            {
                Result("Remote Procedure Call // EndpointMapper", "RPC / EPM", 135, PortTestStatus.Open, "ok"),
                Result("Global Catalog LDAP SSL", "GC LDAP SSL", 3269, PortTestStatus.TimedOut, "timeout")
            };

            string report = PortTestReport.Format("dc01", results, 5000, StartedAt);
            var lines = report.Split(new[] { Environment.NewLine }, StringSplitOptions.None).ToList();

            int headerIndex = lines.FindIndex(l => l.StartsWith("STATUS"));
            Assert.IsTrue(headerIndex >= 0, "the table header should be present");

            string header = lines[headerIndex];
            string firstRow = lines[headerIndex + 2];
            string secondRow = lines[headerIndex + 3];

            Assert.AreEqual(header.IndexOf("PROTOCOL", StringComparison.Ordinal), firstRow.IndexOf("RPC / EPM", StringComparison.Ordinal));
            Assert.AreEqual(header.IndexOf("PROTOCOL", StringComparison.Ordinal), secondRow.IndexOf("GC LDAP SSL", StringComparison.Ordinal));
        }

        [TestMethod]
        public void Format_ReportsTheTargetAndTimeoutInTheHeader()
        {
            string report = PortTestReport.Format("dc01.contoso.com", new List<PortTestResult>(), 5000, StartedAt);

            StringAssert.Contains(report, "Target : dc01.contoso.com");
            StringAssert.Contains(report, "Timeout: 5000 ms per port");
            StringAssert.Contains(report, "Nothing was tested");
        }
    }
}
