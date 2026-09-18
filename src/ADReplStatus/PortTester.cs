using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ADReplStatus
{
    public partial class PortTester : Form
    {
        private bool g_checkAll_rbtn_isChecked = false;

        public PortTester()
        {
            InitializeComponent();
            target_txtbox.Text = $"{AppState.Instance.Target}";
            portProtocolList();
        }

        private void portOverride_btn_CheckedChanged(object sender, EventArgs e)
        {
            if (!port_label.Visible)
            {
                port_label.Visible = true;
                port_txtbox.Visible = true;
                manualTest_btn.Visible = true;
            }
            else
            {
                port_label.Visible = false;
                port_txtbox.Visible = false;
                manualTest_btn.Visible = false;
            }
        }

        private void portProtocolList()
        {
            protocolTesterListBox.CheckOnClick = true;
            protocolTesterListBox.Items.AddRange(PortTestService.Protocols.Select(p => p.Name).ToArray());
        }

        private async void manualTest_btn_Click(object sender, EventArgs e)
        {
            Int32 port;
            if (!Int32.TryParse(port_txtbox.Text, out port) || port < 1 || port > 65535)
            {
                const string errorMessage = "The manual test needs a port number between 1 and 65535.";
                MessageBox.Show(errorMessage, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string target = target_txtbox.Text.Trim();
            if (target.Length == 0)
            {
                MessageBox.Show("Enter a target to test against.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            await runTests(target, new[] { new PortProtocol("Manual test", "Manual", port) });
        }

        private void selectAll_rbtn_CheckedChanged(object sender, EventArgs e)
        {
            g_checkAll_rbtn_isChecked = selectAll_rbtn.Checked;
        }

        private void selectAll_rbtn_Click(object sender, EventArgs e)
        {
            if (selectAll_rbtn.Checked && !g_checkAll_rbtn_isChecked)
            {
                selectAll_rbtn.Checked = false;
                for (int i = 0; i < protocolTesterListBox.Items.Count; i++)
                {
                    protocolTesterListBox.SetItemChecked(i, false);
                }
            }
            else
            {
                selectAll_rbtn.Checked = true;
                g_checkAll_rbtn_isChecked = false;
                for (int i = 0; i < protocolTesterListBox.Items.Count; i++)
                {
                    protocolTesterListBox.SetItemChecked(i, true);
                }
            }
        }

        private async void runTest_btn_Click(object sender, EventArgs e)
        {
            string target = target_txtbox.Text.Trim();
            if (target.Length == 0)
            {
                MessageBox.Show("Enter a target to test against.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            var protocols = protocolTesterListBox.CheckedItems
                .Cast<object>()
                .Select(item => PortTestService.FindByName(item.ToString()))
                .Where(protocol => protocol != null)
                .ToList();

            if (protocols.Count == 0)
            {
                MessageBox.Show("Select at least one protocol to test.", "Nothing selected", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                return;
            }

            await runTests(target, protocols);
        }

        /// <summary>
        /// Tests every requested port in parallel, so a run takes as long as its slowest port rather
        /// than the sum of them all, then reports the reachable and the unreachable ports together.
        /// </summary>
        private async Task runTests(string target, IList<PortProtocol> protocols)
        {
            const Int32 timeoutMs = PortTestService.DefaultTimeoutMs;
            DateTime startedAt = DateTime.Now;

            setTestingEnabled(false);
            results_txtbox.Text = $"Testing {protocols.Count} port(s) on {target}, allowing up to {timeoutMs} ms each...";

            try
            {
                PortTestResult[] results = await Task.WhenAll(protocols.Select(p => PortTestService.TestPortAsync(target, p, timeoutMs)));

                foreach (var result in results)
                {
                    Logger.Log($"Port test {target}:{result.Port} ({result.Protocol}) - {result.StatusText}: {result.Detail}");
                }

                results_txtbox.Text = PortTestReport.Format(target, results, timeoutMs, startedAt);
                results_txtbox.SelectionStart = 0;
                results_txtbox.ScrollToCaret();
            }
            catch (Exception ex)
            {
                results_txtbox.Text = $"The port test could not be run:{Environment.NewLine}{Environment.NewLine}{ex.Message}";
                Logger.Log($"Port test against {target} could not be run: {ex.Message}");
                MessageBox.Show($"{ex.Message}", "ERROR", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
            }
            finally
            {
                setTestingEnabled(true);
            }
        }

        private void setTestingEnabled(bool enabled)
        {
            runTest_btn.Enabled = enabled;
            manualTest_btn.Enabled = enabled;
            Cursor = enabled ? Cursors.Default : Cursors.WaitCursor;
        }

        private void exportResults_btn_Click(object sender, EventArgs e)
        {
            if (results_txtbox.Text.Length == 0)
            {
                new Thread(() => MessageBox.Show("Cannot export an empty results report!", "No results available", MessageBoxButtons.OK, MessageBoxIcon.Exclamation)).Start();
            }
            else
            {
                try
                {
                    System.IO.File.WriteAllLines("PortTester_Results.txt", results_txtbox.Lines);
                    new Thread(() => MessageBox.Show($"Results exported to: {Application.StartupPath}\\PortTester_Results.txt", "Successfl export", MessageBoxButtons.OK, MessageBoxIcon.Information)).Start();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"{ex.Message}", "ERROR", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                }
            }
        }

        private void PortTester_Load(object sender, EventArgs e)
        {
            if (AppState.Instance.DarkMode)
            {
                BackColor = Color.FromArgb(32, 32, 32);

                foreach (var control in Controls)
                {
                    switch (control)
                    {
                        case Label _:
                            ((Label)control).BackColor = Color.FromArgb(32, 32, 32);
                            ((Label)control).ForeColor = Color.White;
                            break;

                        case TextBox _:
                            ((TextBox)control).BackColor = Color.FromArgb(32, 32, 32);
                            ((TextBox)control).ForeColor = Color.White;
                            break;

                        case Button _:
                            ((Button)control).BackColor = Color.FromArgb(32, 32, 32);
                            ((Button)control).ForeColor = Color.White;
                            break;

                        case CheckBox _:
                            ((CheckBox)control).BackColor = Color.FromArgb(32, 32, 32);
                            ((CheckBox)control).ForeColor = Color.White;
                            break;

                        case RadioButton _:
                            ((RadioButton)control).BackColor = Color.FromArgb(32, 32, 32);
                            ((RadioButton)control).ForeColor = Color.White;
                            break;

                        case ListBox _:
                            ((ListBox)control).BackColor = Color.FromArgb(32, 32, 32);
                            ((ListBox)control).ForeColor = Color.White;
                            break;
                    }
                }
            }
        }
    }
}
