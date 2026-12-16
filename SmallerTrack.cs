using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class SmallerTrack
{
    private const string Title = "Smaller Track";
    private const string SettingsPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\PrecisionTouchPad";
    private const string BackupName = "SmallerTrackOriginalEdges";
    private const string LeftName = "SuperCurtainLeft";
    private const string RightName = "SuperCurtainRight";

    // Edge zones as a share of the touchpad width. Tuned for the ASUS Vivobook S16 (Snapdragon X2 Elite).
    private const int LeftPercent = 10;
    private const int RightPercent = 20;
    private static readonly string Preset = "Left " + LeftPercent + "%  ·  Right " + RightPercent + "%";

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try
        {
            if (args.Length == 0)
            {
                Application.Run(CreateWindow());
                return 0;
            }

            if (args.Length != 1 || (args[0] != "--apply" && args[0] != "--restore"))
                throw new ArgumentException("Open SmallerTrack.exe to use the utility.");

            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
                    throw new InvalidOperationException("Administrator approval is required to update touchpad settings.");
            }

            using (var writer = new Mutex(false, @"Global\SmallerTrackEdgeSettings"))
            {
                // Serialize the backup and writes even if two windows request an update.
                try { writer.WaitOne(); }
                catch (AbandonedMutexException) { }
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.CreateSubKey(SettingsPath))
                    {
                        if (args[0] == "--apply")
                            Apply(key, EdgesFor(Touchpad.WidthInHundredthsOfMm()));
                        else
                            Restore(key);
                    }
                }
                finally
                {
                    writer.ReleaseMutex();
                }
            }
            return 0;
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static Form CreateWindow()
    {
        var window = new Form
        {
            Text = Title,
            Font = SystemFonts.MessageBoxFont,
            AutoScaleMode = AutoScaleMode.Font,
            ClientSize = new Size(440, 205),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            StartPosition = FormStartPosition.CenterScreen
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 4
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 29));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 29));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
        window.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "ASUS Vivobook S16  |  " + Preset
        }, 0, 0);
        layout.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "Widens Windows palm-rejection zones. Some edge touches or clicks may still register. " +
                   "Restart Windows after applying or restoring."
        }, 0, 1);
        var status = new Label { Dock = DockStyle.Fill };
        layout.Controls.Add(status, 0, 2);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        layout.Controls.Add(actions, 0, 3);
        var apply = new Button { Text = "Apply", AutoSize = true, Height = 30 };
        var restore = new Button { Text = "Restore original settings", AutoSize = true, Height = 30 };
        actions.Controls.Add(apply);
        actions.Controls.Add(restore);

        int[] edges = null;
        string widthError = null;
        try { edges = EdgesFor(Touchpad.WidthInHundredthsOfMm()); }
        catch (Exception error) { widthError = error.Message; }

        Action refresh = delegate
        {
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(SettingsPath))
            {
                restore.Enabled = key != null && key.GetValue(BackupName) != null;
                apply.Enabled = edges != null;
                if (edges == null)
                {
                    status.Text = widthError;
                    return;
                }
                bool saved = key != null && Equals(key.GetValue(LeftName), edges[0])
                    && Equals(key.GetValue(RightName), edges[1]);
                status.Text = string.Format(CultureInfo.CurrentCulture, "Touchpad {0:0.0} mm wide. The {1}% / {2}% settings are {3}.",
                    edges[2] / 100.0, LeftPercent, RightPercent, saved ? "saved" : "not saved");
            }
        };
        apply.Click += delegate { if (RunElevated(window, "--apply")) refresh(); };
        restore.Click += delegate { if (RunElevated(window, "--restore")) refresh(); };
        refresh();
        return window;
    }

    private static bool RunElevated(Form owner, string argument)
    {
        try
        {
            using (Process child = Process.Start(new ProcessStartInfo(Application.ExecutablePath, argument)
            {
                UseShellExecute = true,
                Verb = "runas",
                ErrorDialogParentHandle = owner.Handle
            }))
            {
                child.WaitForExit();
                if (child.ExitCode != 0)
                    return false;
            }
            MessageBox.Show(owner, "Restart Windows to load the saved touchpad settings.",
                Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }
        catch (Win32Exception error)
        {
            if (error.NativeErrorCode != 1223)
                MessageBox.Show(owner, error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    // Returns { left, right, width }, all in 0.01 mm.
    private static int[] EdgesFor(int width)
    {
        return new[]
        {
            (int)Math.Round(width * LeftPercent / 100.0),
            (int)Math.Round(width * RightPercent / 100.0),
            width
        };
    }

    private static void Apply(RegistryKey key, int[] edges)
    {
        string[] previous = ReadBackup(key);
        if (previous == null)
        {
            previous = new[] { EncodeEdge(key, LeftName), EncodeEdge(key, RightName) };
            key.SetValue(BackupName, previous, RegistryValueKind.MultiString);
            key.Flush();
        }

        key.SetValue(LeftName, edges[0], RegistryValueKind.DWord);
        key.SetValue(RightName, edges[1], RegistryValueKind.DWord);
    }

    private static void Restore(RegistryKey key)
    {
        string[] previous = ReadBackup(key);
        if (previous == null)
            return;

        WriteEdge(key, LeftName, DecodeEdge(previous[0]));
        WriteEdge(key, RightName, DecodeEdge(previous[1]));
        key.DeleteValue(BackupName);
    }

    private static string[] ReadBackup(RegistryKey key)
    {
        object value = key.GetValue(BackupName);
        if (value == null)
            return null;
        var backup = value as string[];
        if (backup == null || backup.Length != 2)
            throw new InvalidOperationException("The saved original edge settings could not be read.");
        DecodeEdge(backup[0]);
        DecodeEdge(backup[1]);
        return backup;
    }

    private static string EncodeEdge(RegistryKey key, string name)
    {
        object value = key.GetValue(name);
        if (value == null)
            return "missing";
        if (!(value is int))
            throw new InvalidOperationException("Unexpected registry value for " + name + ".");
        return ((int)value).ToString(CultureInfo.InvariantCulture);
    }

    private static int? DecodeEdge(string entry)
    {
        if (entry == "missing")
            return null;
        int value;
        if (!int.TryParse(entry, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            throw new InvalidOperationException("The saved original edge settings could not be read.");
        return value;
    }

    private static void WriteEdge(RegistryKey key, string name, int? value)
    {
        if (value.HasValue)
            key.SetValue(name, value.Value, RegistryValueKind.DWord);
        else
            key.DeleteValue(name, false);
    }
}

// Reads the physical X range that the precision touchpad reports in its HID descriptor.
internal static class Touchpad
{
    private const uint RimTypeHid = 2;
    private const uint RidiPreparsedData = 0x20000005;
    private const uint RidiDeviceInfo = 0x2000000b;
    private const int HidpStatusSuccess = 0x00110000;
    private const int ValueCapsSize = 72;

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDeviceList
    {
        public IntPtr Device;
        public uint Type;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceList([Out] RawInputDeviceList[] list, ref uint count, uint size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, byte[] data, ref uint size);

    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(byte[] preparsedData, byte[] capabilities);

    [DllImport("hid.dll")]
    private static extern int HidP_GetValueCaps(int reportType, byte[] valueCaps, ref ushort length, byte[] preparsedData);

    public static int WidthInHundredthsOfMm()
    {
        uint count = 0;
        uint itemSize = (uint)Marshal.SizeOf(typeof(RawInputDeviceList));
        GetRawInputDeviceList(null, ref count, itemSize);
        var devices = new RawInputDeviceList[count];
        if (count == 0 || GetRawInputDeviceList(devices, ref count, itemSize) == uint.MaxValue)
            throw new InvalidOperationException("Windows did not list any input devices.");

        foreach (RawInputDeviceList device in devices)
        {
            if (device.Type != RimTypeHid)
                continue;
            byte[] info = Query(device.Device, RidiDeviceInfo, true);
            // RID_DEVICE_INFO: cbSize, dwType, then RID_DEVICE_INFO_HID (vendor, product, version, usage page, usage).
            if (info == null || BitConverter.ToUInt16(info, 20) != 0x0D || BitConverter.ToUInt16(info, 22) != 0x05)
                continue;
            byte[] preparsed = Query(device.Device, RidiPreparsedData, false);
            if (preparsed == null)
                continue;
            int width = XWidth(preparsed);
            if (width > 0)
                return width;
        }
        throw new InvalidOperationException("No precision touchpad reporting its physical size was found.");
    }

    private static byte[] Query(IntPtr device, uint command, bool deviceInfo)
    {
        uint size = 0;
        GetRawInputDeviceInfo(device, command, null, ref size);
        if (size == 0)
            return null;
        var data = new byte[size];
        if (deviceInfo)
            BitConverter.GetBytes(size).CopyTo(data, 0);
        return GetRawInputDeviceInfo(device, command, data, ref size) == uint.MaxValue ? null : data;
    }

    private static int XWidth(byte[] preparsed)
    {
        var caps = new byte[64];
        if (HidP_GetCaps(preparsed, caps) != HidpStatusSuccess)
            return 0;
        ushort length = BitConverter.ToUInt16(caps, 48); // NumberInputValueCaps
        if (length == 0)
            return 0;
        var values = new byte[length * ValueCapsSize];
        if (HidP_GetValueCaps(0, values, ref length, preparsed) != HidpStatusSuccess)
            return 0;

        int widest = 0;
        for (int i = 0; i < length; i++)
        {
            int o = i * ValueCapsSize;
            bool isRange = values[o + 12] != 0;
            if (BitConverter.ToUInt16(values, o) != 0x01 || isRange || BitConverter.ToUInt16(values, o + 56) != 0x30)
                continue; // Not Generic Desktop X.
            int exponent = (int)(BitConverter.ToUInt32(values, o + 32) & 0xF);
            if (exponent > 7)
                exponent -= 16;
            uint units = BitConverter.ToUInt32(values, o + 36);
            long span = (long)BitConverter.ToInt32(values, o + 52) - BitConverter.ToInt32(values, o + 48);
            double mm;
            if (units == 0x11)
                mm = span * Math.Pow(10, exponent) * 10;   // centimetres
            else if (units == 0x13)
                mm = span * Math.Pow(10, exponent) * 25.4; // inches
            else
                continue;
            int hundredths = (int)Math.Round(mm * 100);
            // Ignore implausible sizes (under 3 cm or over 30 cm).
            if (hundredths >= 3000 && hundredths <= 30000 && hundredths > widest)
                widest = hundredths;
        }
        return widest;
    }
}
