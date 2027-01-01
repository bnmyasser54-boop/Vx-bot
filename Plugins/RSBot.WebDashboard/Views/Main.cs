using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using RSBot.Core;

namespace RSBot.WebDashboard.Views
{
    public class Main : UserControl
    {
        private readonly Button btnToggle;
        private readonly Button btnOpen;
        private readonly Label lblStatus;
        private readonly NumericUpDown numPort;

        public Main()
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(12);

            var lblTitle = new Label
            {
                Text = "Live Web Dashboard",
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(12, 12),
            };

            var lblDesc = new Label
            {
                Text = "Opens a beautiful HTML page in your browser showing live bot & character data.",
                AutoSize = true,
                Location = new Point(12, 44),
            };

            var lblPort = new Label
            {
                Text = "Port:",
                AutoSize = true,
                Location = new Point(12, 82),
            };

            numPort = new NumericUpDown
            {
                Minimum = 1024,
                Maximum = 65535,
                Value = DashboardServer.DefaultPort,
                Location = new Point(52, 78),
                Width = 80,
            };

            btnToggle = new Button
            {
                Text = "Start Dashboard",
                Location = new Point(12, 112),
                Width = 160,
                Height = 36,
            };
            btnToggle.Click += BtnToggle_Click;

            btnOpen = new Button
            {
                Text = "Open in Browser",
                Location = new Point(180, 112),
                Width = 160,
                Height = 36,
                Enabled = false,
            };
            btnOpen.Click += BtnOpen_Click;

            lblStatus = new Label
            {
                Text = "Dashboard is stopped.",
                AutoSize = true,
                Location = new Point(12, 160),
            };

            Controls.Add(lblTitle);
            Controls.Add(lblDesc);
            Controls.Add(lblPort);
            Controls.Add(numPort);
            Controls.Add(btnToggle);
            Controls.Add(btnOpen);
            Controls.Add(lblStatus);

            RefreshState();
        }

        private void BtnToggle_Click(object sender, EventArgs e)
        {
            try
            {
                if (DashboardServer.IsRunning)
                {
                    DashboardServer.Stop();
                    Log.Notify("[Web Dashboard] Stopped.");
                }
                else
                {
                    DashboardServer.Start((int)numPort.Value);
                    Log.Notify($"[Web Dashboard] Started on http://localhost:{DashboardServer.Port}");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Failed to toggle dashboard:\n{ex.Message}",
                    "Web Dashboard",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }

            RefreshState();
        }

        private void BtnOpen_Click(object sender, EventArgs e)
        {
            try
            {
                Process.Start(
                    new ProcessStartInfo
                    {
                        FileName = DashboardServer.Url,
                        UseShellExecute = true,
                    }
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Failed to open browser:\n{ex.Message}",
                    "Web Dashboard",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        private void RefreshState()
        {
            bool running = DashboardServer.IsRunning;
            btnToggle.Text = running ? "Stop Dashboard" : "Start Dashboard";
            btnOpen.Enabled = running;
            numPort.Enabled = !running;
            lblStatus.Text = running
                ? $"Running at {DashboardServer.Url}"
                : "Dashboard is stopped.";
        }
    }
}
