using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ADReplStatus.Tests
{
    [TestClass]
    public class PortTestServiceTests
    {
        [TestMethod]
        public void Protocols_CoverTheStandardActiveDirectoryPorts()
        {
            var ports = PortTestService.Protocols.Select(p => p.Port).ToList();

            CollectionAssert.AreEquivalent(new[] { 135, 389, 636, 53, 3268, 3269, 88, 445 }, ports);
        }

        [TestMethod]
        public void FindByName_ReturnsTheMatchingProtocol()
        {
            var protocol = PortTestService.FindByName("Global Catalog LDAP SSL");

            Assert.IsNotNull(protocol);
            Assert.AreEqual(3269, protocol.Port);
        }

        [TestMethod]
        public void FindByName_UnknownProtocol_ReturnsNull()
        {
            Assert.IsNull(PortTestService.FindByName("Not a protocol"));
        }

        [TestMethod]
        public async Task TestPortAsync_UnresolvableHost_ReportsAFailureInsteadOfThrowing()
        {
            var result = await PortTestService.TestPortAsync("host.invalid.tld.that.does.not.exist", 389, "LDAP", "LDAP", 2000);

            Assert.IsFalse(result.Succeeded);
            Assert.AreEqual(389, result.Port);
            Assert.IsFalse(string.IsNullOrEmpty(result.Detail), "a failed test must explain why it failed");
        }

        [TestMethod]
        public async Task TestPortAsync_ClosedPort_ReportsAFailureInsteadOfThrowing()
        {
            var result = await PortTestService.TestPortAsync("127.0.0.1", 1, "Manual test", "Manual", 2000);

            Assert.IsFalse(result.Succeeded);
            Assert.IsFalse(string.IsNullOrEmpty(result.Detail));
        }

        [TestMethod]
        public async Task TestPortAsync_UnroutableHost_GivesUpOnceTheTimeoutElapses()
        {
            // 203.0.113.0/24 is the TEST-NET-3 documentation range: it never answers, so the
            // connect only ends when our own timeout fires.
            var stopwatch = Stopwatch.StartNew();
            var result = await PortTestService.TestPortAsync("203.0.113.1", 389, "LDAP", "LDAP", 1500);
            stopwatch.Stop();

            Assert.IsFalse(result.Succeeded);
            Assert.IsTrue(stopwatch.ElapsedMilliseconds < 10000, $"timed out after {stopwatch.ElapsedMilliseconds} ms, so the timeout was not honoured");
        }
    }
}
