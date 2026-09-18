using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace ADReplStatus
{
    public enum PortTestStatus
    {
        Open,
        Refused,
        TimedOut,
        DnsFailure,
        Failed
    }

    /// <summary>
    /// An Active Directory protocol and the TCP port it listens on.
    /// </summary>
    public class PortProtocol
    {
        public PortProtocol(string name, string shortName, int port)
        {
            Name = name;
            ShortName = shortName;
            Port = port;
        }

        /// <summary>Descriptive name, as shown in the protocol picker.</summary>
        public string Name { get; private set; }

        /// <summary>Abbreviated name, used in the results table so the columns stay narrow.</summary>
        public string ShortName { get; private set; }

        public int Port { get; private set; }
    }

    public class PortTestResult
    {
        public string Protocol { get; set; }

        public string ShortProtocol { get; set; }

        public int Port { get; set; }

        public PortTestStatus Status { get; set; }

        /// <summary>Endpoint pair for a successful connection, or the failure reason for everything else.</summary>
        public string Detail { get; set; }

        public long ElapsedMs { get; set; }

        public bool Succeeded
        {
            get { return Status == PortTestStatus.Open; }
        }

        public string StatusText
        {
            get
            {
                switch (Status)
                {
                    case PortTestStatus.Open:
                        return "OPEN";

                    case PortTestStatus.Refused:
                        return "REFUSED";

                    case PortTestStatus.TimedOut:
                        return "TIMED OUT";

                    case PortTestStatus.DnsFailure:
                        return "DNS ERROR";

                    default:
                        return "FAILED";
                }
            }
        }
    }

    public static class PortTestService
    {
        /// <summary>
        /// A filtered port never answers, so without a timeout the connect sits on the OS SYN
        /// retransmit schedule for ~21 seconds before it gives up.
        /// </summary>
        public const int DefaultTimeoutMs = 5000;

        private static readonly PortProtocol[] s_protocols =
        {
            new PortProtocol("Remote Procedure Call // EndpointMapper", "RPC / EPM", 135),
            new PortProtocol("LDAP", "LDAP", 389),
            new PortProtocol("LDAP SSL", "LDAP SSL", 636),
            new PortProtocol("Domain Name Service", "DNS", 53),
            new PortProtocol("Global Catalog LDAP", "GC LDAP", 3268),
            new PortProtocol("Global Catalog LDAP SSL", "GC LDAP SSL", 3269),
            new PortProtocol("Kerberos authentication", "Kerberos", 88),
            new PortProtocol("SMB, NetLogon, SamR", "SMB / NetLogon", 445)
        };

        public static IReadOnlyList<PortProtocol> Protocols
        {
            get { return s_protocols; }
        }

        public static PortProtocol FindByName(string name)
        {
            return s_protocols.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.Ordinal));
        }

        public static Task<PortTestResult> TestPortAsync(string target, PortProtocol protocol, int timeoutMs)
        {
            return TestPortAsync(target, protocol.Port, protocol.Name, protocol.ShortName, timeoutMs);
        }

        /// <summary>
        /// Opens a TCP connection to <paramref name="target"/> and reports what happened. Never throws:
        /// a port that refuses, times out or fails to resolve comes back as a result, not an exception,
        /// so every tested port ends up in the report.
        /// </summary>
        public static async Task<PortTestResult> TestPortAsync(string target, int port, string protocolName, string shortName, int timeoutMs)
        {
            var result = new PortTestResult
            {
                Protocol = protocolName,
                ShortProtocol = shortName,
                Port = port
            };

            var stopwatch = Stopwatch.StartNew();

            using (var timeoutCancellation = new CancellationTokenSource())
            using (var client = new TcpClient())
            {
                try
                {
                    Task connect = client.ConnectAsync(target, port);
                    Task finished = await Task.WhenAny(connect, Task.Delay(timeoutMs, timeoutCancellation.Token)).ConfigureAwait(false);

                    if (finished != connect)
                    {
                        result.Status = PortTestStatus.TimedOut;
                        result.Detail = $"No response within {timeoutMs} ms - the port is filtered or the host is down.";

                        // Disposing the client aborts the pending connect; observe the fault it
                        // raises so it does not surface later as an unobserved task exception.
                        Observe(connect);
                        return result;
                    }

                    timeoutCancellation.Cancel();
                    await connect.ConfigureAwait(false);

                    result.Status = PortTestStatus.Open;
                    result.Detail = $"{client.Client.LocalEndPoint} -> {client.Client.RemoteEndPoint}";
                    return result;
                }
                catch (SocketException ex)
                {
                    result.Status = Classify(ex.SocketErrorCode);
                    result.Detail = ex.Message;
                    return result;
                }
                catch (Exception ex)
                {
                    result.Status = PortTestStatus.Failed;
                    result.Detail = ex.Message;
                    return result;
                }
                finally
                {
                    stopwatch.Stop();
                    result.ElapsedMs = stopwatch.ElapsedMilliseconds;
                }
            }
        }

        private static PortTestStatus Classify(SocketError error)
        {
            switch (error)
            {
                case SocketError.ConnectionRefused:
                    return PortTestStatus.Refused;

                case SocketError.TimedOut:
                    return PortTestStatus.TimedOut;

                case SocketError.HostNotFound:
                case SocketError.NoData:
                case SocketError.TryAgain:
                    return PortTestStatus.DnsFailure;

                default:
                    return PortTestStatus.Failed;
            }
        }

        private static void Observe(Task task)
        {
            task.ContinueWith(
                t => { AggregateException ignored = t.Exception; },
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }
}
