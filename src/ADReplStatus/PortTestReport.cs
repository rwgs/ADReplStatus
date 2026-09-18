using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ADReplStatus
{
    /// <summary>
    /// Renders port test results as a fixed-width table. The form is laid out in Consolas, so the
    /// columns line up in the results box and in the exported text file.
    /// </summary>
    public static class PortTestReport
    {
        private const string StatusHeader = "STATUS";
        private const string PortHeader = "PORT";
        private const string ProtocolHeader = "PROTOCOL";
        private const string TimeHeader = "TIME";
        private const int ColumnGap = 2;

        /// <summary>Roughly the number of characters the results box shows before it wraps.</summary>
        private const int LineWidth = 60;

        public static string Format(string target, IList<PortTestResult> results, int timeoutMs, DateTime startedAt)
        {
            var report = new StringBuilder();

            report.AppendLine($"Target : {target}");
            report.AppendLine($"Started: {startedAt:yyyy-MM-dd HH:mm:ss}");
            report.AppendLine($"Timeout: {timeoutMs} ms per port");
            report.AppendLine();

            if (results == null || results.Count == 0)
            {
                report.AppendLine("Nothing was tested - no protocols were selected.");
                return report.ToString();
            }

            int portWidth = Widest(PortHeader, results.Select(r => r.Port.ToString()));

            AppendTable(report, results, portWidth);

            int reachable = results.Count(r => r.Succeeded);
            report.AppendLine();
            report.AppendLine($"Summary: {reachable} of {results.Count} reachable, {results.Count - reachable} failed.");

            AppendDetails(report, results, portWidth);

            return report.ToString();
        }

        private static void AppendTable(StringBuilder report, IList<PortTestResult> results, int portWidth)
        {
            int statusWidth = Widest(StatusHeader, results.Select(r => r.StatusText));
            int protocolWidth = Widest(ProtocolHeader, results.Select(r => r.ShortProtocol));
            int timeWidth = Widest(TimeHeader, results.Select(FormatElapsed));

            report.AppendLine(Row(
                StatusHeader.PadRight(statusWidth),
                PortHeader.PadRight(portWidth),
                ProtocolHeader.PadRight(protocolWidth),
                TimeHeader.PadRight(timeWidth)));

            report.AppendLine(Row(
                new string('-', statusWidth),
                new string('-', portWidth),
                new string('-', protocolWidth),
                new string('-', timeWidth)));

            foreach (var result in results)
            {
                report.AppendLine(Row(
                    result.StatusText.PadRight(statusWidth),
                    result.Port.ToString().PadLeft(portWidth),
                    (result.ShortProtocol ?? string.Empty).PadRight(protocolWidth),
                    FormatElapsed(result).PadLeft(timeWidth)));
            }
        }

        private static void AppendDetails(StringBuilder report, IList<PortTestResult> results, int portWidth)
        {
            // Two leading spaces, the port number, then two more before the protocol name.
            string indent = new string(' ', portWidth + (ColumnGap * 2));

            report.AppendLine();
            report.AppendLine("Details");
            report.AppendLine("-------");

            foreach (var result in results)
            {
                report.AppendLine($"  {result.Port.ToString().PadLeft(portWidth)}  {result.Protocol}");

                foreach (var line in Wrap($"{result.StatusText}: {result.Detail}", LineWidth - indent.Length))
                {
                    report.AppendLine(indent + line);
                }

                report.AppendLine();
            }
        }

        /// <summary>
        /// Breaks text on word boundaries so a long socket error keeps the detail block's hanging
        /// indent instead of being wrapped back to column zero by the results box.
        /// </summary>
        private static IEnumerable<string> Wrap(string text, int width)
        {
            var lines = new List<string>();

            if (string.IsNullOrEmpty(text))
            {
                return lines;
            }

            var line = new StringBuilder();
            foreach (var word in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > width)
                {
                    lines.Add(line.ToString());
                    line.Clear();
                }

                if (line.Length > 0)
                {
                    line.Append(' ');
                }

                line.Append(word);
            }

            if (line.Length > 0)
            {
                lines.Add(line.ToString());
            }

            return lines;
        }

        private static string Row(string status, string port, string protocol, string time)
        {
            string gap = new string(' ', ColumnGap);
            return string.Concat(status, gap, port, gap, protocol, gap, time).TrimEnd();
        }

        private static string FormatElapsed(PortTestResult result)
        {
            return $"{result.ElapsedMs} ms";
        }

        private static int Widest(string header, IEnumerable<string> values)
        {
            int widest = header.Length;
            foreach (var value in values)
            {
                int length = (value ?? string.Empty).Length;
                if (length > widest)
                {
                    widest = length;
                }
            }

            return widest;
        }
    }
}
