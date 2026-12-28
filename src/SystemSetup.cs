using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;

namespace HadoPrint
{
    public static class SystemSetup
    {
        public static List<string> GetLocalLanIps()
        {
            List<string> ips = new List<string>();
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                foreach (NetworkInterface nic in nics)
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                    string desc = (nic.Description + " " + nic.Name).ToLowerInvariant();
                    if (desc.Contains("virtual") || desc.Contains("vmware") || desc.Contains("virtualbox") || desc.Contains("vEthernet"))
                        continue;

                    IPInterfaceProperties props = nic.GetIPProperties();
                    foreach (UnicastIPAddressInformation addr in props.UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string ip = addr.Address.ToString();
                            if (!ip.StartsWith("127.") && !ip.StartsWith("169.254."))
                            {
                                ips.Add(ip);
                            }
                        }
                    }
                }
            }
            catch { }

            if (ips.Count == 0)
            {
                try
                {
                    foreach (IPAddress ip in Dns.GetHostAddresses(Dns.GetHostName()))
                    {
                        if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                        {
                            ips.Add(ip.ToString());
                        }
                    }
                }
                catch { }
            }

            if (ips.Count == 0) ips.Add("127.0.0.1");
            return ips;
        }

        public static string GetPrimaryLanIp()
        {
            List<string> list = GetLocalLanIps();
            foreach (string ip in list)
            {
                if (ip.StartsWith("192.168.") || ip.StartsWith("10.")) return ip;
            }
            return list[0];
        }

        private static string EscapePsSingleQuoted(string val)
        {
            return (val ?? "").Replace("'", "''");
        }

        public static bool RunElevatedPowerShell(string scriptBody, out string message)
        {
            message = "";
            string tempScript = Path.Combine(Path.GetTempPath(), "hadoprint_setup_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".ps1");
            try
            {
                File.WriteAllText(tempScript, scriptBody, new UTF8Encoding(true));
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "powershell.exe";
                psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + tempScript + "\"";
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                psi.WindowStyle = ProcessWindowStyle.Normal;

                Process p = Process.Start(psi);
                if (p != null)
                {
                    p.WaitForExit(30000);
                    if (p.ExitCode == 0)
                    {
                        message = "Đã thực thi thành công.";
                        return true;
                    }
                    message = "Lệnh kết thúc với mã " + p.ExitCode + ". Vui lòng kiểm tra cửa sổ PowerShell.";
                    return false;
                }
                message = "Không thể khởi chạy PowerShell.";
                return false;
            }
            catch (Exception ex)
            {
                message = "Người dùng hủy cấp quyền hoặc có lỗi: " + ex.Message;
                return false;
            }
            finally
            {
                try { if (File.Exists(tempScript)) File.Delete(tempScript); } catch { }
            }
        }

        public static bool SetupLaptopFirewallAndShare(string printerName, string shareName, int httpPort, int rawPort, int udpPort, out string message)
        {
            if (string.IsNullOrEmpty(shareName)) shareName = "MayInNhiet";
            string safePrinter = EscapePsSingleQuoted(printerName);
            string safeShare = EscapePsSingleQuoted(shareName);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("$ErrorActionPreference = 'Continue'");
            sb.AppendLine("Write-Host '=== CAU HINH HADO PRINT TREN LAPTOP ===' -ForegroundColor Cyan");
            sb.AppendLine("Write-Host '1. Mo cong Firewall cho Hado Print...'");
            sb.AppendLine("netsh advfirewall firewall delete rule name=\"Hado Print HTTP\" | Out-Null");
            sb.AppendLine("netsh advfirewall firewall delete rule name=\"Hado Print RAW 9100\" | Out-Null");
            sb.AppendLine("netsh advfirewall firewall delete rule name=\"Hado Print Discovery\" | Out-Null");
            sb.AppendLine("netsh advfirewall firewall add rule name=\"Hado Print HTTP\" dir=in action=allow protocol=TCP localport=" + httpPort + " profile=private,domain | Out-Null");
            sb.AppendLine("netsh advfirewall firewall add rule name=\"Hado Print RAW 9100\" dir=in action=allow protocol=TCP localport=" + rawPort + " profile=private,domain | Out-Null");
            sb.AppendLine("netsh advfirewall firewall add rule name=\"Hado Print Discovery\" dir=in action=allow protocol=UDP localport=" + udpPort + " profile=private,domain | Out-Null");
            sb.AppendLine("netsh advfirewall firewall set rule group=\"File and Printer Sharing\" new enable=Yes | Out-Null");
            sb.AppendLine("Write-Host '   -> Da mo cong TCP " + httpPort + ", TCP " + rawPort + ", UDP " + udpPort + " va File and Printer Sharing.' -ForegroundColor Green");

            if (!string.IsNullOrEmpty(printerName))
            {
                sb.AppendLine("Write-Host '2. Bat chia se may in: " + safePrinter + " -> " + safeShare + "'");
                sb.AppendLine("try {");
                sb.AppendLine("  Set-Printer -Name '" + safePrinter + "' -Shared $true -ShareName '" + safeShare + "' -ErrorAction Stop");
                sb.AppendLine("  Write-Host '   -> Da chia se thanh cong! Dia chi: \\\\" + GetPrimaryLanIp() + "\\" + safeShare + "' -ForegroundColor Green");
                sb.AppendLine("} catch {");
                sb.AppendLine("  Write-Host ('   -> Loi chia se may in: ' + $_.Exception.Message) -ForegroundColor Red");
                sb.AppendLine("}");
            }

            sb.AppendLine("Write-Host ''");
            sb.AppendLine("Write-Host 'Hoan tat! Nhan phim bat ky de dong...' -ForegroundColor Yellow");
            sb.AppendLine("$null = $Host.UI.RawUI.ReadKey('NoEcho,IncludeKeyDown')");

            return RunElevatedPowerShell(sb.ToString(), out message);
        }

        public static bool ConnectSharedPrinterOnPc(string laptopHost, string shareName, out string message)
        {
            message = "";
            if (string.IsNullOrEmpty(laptopHost) || string.IsNullOrEmpty(shareName))
            {
                message = "Thiếu địa chỉ Laptop hoặc tên chia sẻ máy in.";
                return false;
            }
            string unc = "\\\\" + laptopHost.Trim() + "\\" + shareName.Trim();
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "rundll32.exe";
                psi.Arguments = "printui.dll,PrintUIEntry /in /n \"" + unc + "\"";
                psi.UseShellExecute = true;
                Process.Start(psi);
                message = "Đang kết nối tới " + unc + ". Nếu Windows hỏi tài khoản, hãy nhập tài khoản Windows của Laptop.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Lỗi kết nối máy in chia sẻ: " + ex.Message;
                return false;
            }
        }

        public static List<string> GetInstalledPrinterDrivers()
        {
            List<string> drivers = new List<string>();
            try
            {
                // Read directly from registry (works without elevation and runs instantly)
                string[] roots = new string[]
                {
                    @"SYSTEM\CurrentControlSet\Control\Print\Environments\Windows x64\Drivers\Version-3",
                    @"SYSTEM\CurrentControlSet\Control\Print\Environments\Windows x64\Drivers\Version-4"
                };
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string root in roots)
                {
                    using (Microsoft.Win32.RegistryKey rk = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(root))
                    {
                        if (rk == null) continue;
                        foreach (string name in rk.GetSubKeyNames())
                        {
                            if (!string.IsNullOrEmpty(name) && !seen.Contains(name))
                            {
                                seen.Add(name);
                                drivers.Add(name);
                            }
                        }
                    }
                }
                drivers.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch { }
            return drivers;
        }

        public static string GetDefaultWatchFolder()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "HadoPrint_AutoIn");
        }

        public static bool InstallRawTcp9100PrinterOnPc(string laptopIp, int rawPort, string newPrinterName, string driverName, out string message)
        {
            return InstallRawTcp9100PrinterOnPc(laptopIp, rawPort, newPrinterName, driverName, "", 0, 0, out message);
        }

        public static bool InstallRawTcp9100PrinterOnPc(string laptopIp, int rawPort, string newPrinterName, string driverName, string preferredPaperName, double paperWidthMm, double paperHeightMm, out string message)
        {
            if (string.IsNullOrEmpty(newPrinterName)) newPrinterName = "MayInNhiet_LAN";
            if (string.IsNullOrEmpty(driverName)) driverName = "";
            string safeIp = EscapePsSingleQuoted(laptopIp.Trim());
            string safeName = EscapePsSingleQuoted(newPrinterName.Trim());
            string safeDriver = EscapePsSingleQuoted(driverName.Trim());
            string safePaper = EscapePsSingleQuoted((preferredPaperName ?? "").Trim());
            string portName = "IP_" + safeIp + "_" + rawPort;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("$ErrorActionPreference = 'Continue'");
            sb.AppendLine("Write-Host '=== CAI MAY IN CTRL+P QUA CONG TCP " + rawPort + " ===' -ForegroundColor Cyan");
            sb.AppendLine("try {");
            sb.AppendLine("  if (-not (Get-PrinterPort -Name '" + portName + "' -ErrorAction SilentlyContinue)) {");
            sb.AppendLine("    Add-PrinterPort -Name '" + portName + "' -PrinterHostAddress '" + safeIp + "' -PortNumber " + rawPort);
            sb.AppendLine("  }");
            sb.AppendLine("  $drvObj = Get-PrinterDriver -Name '" + safeDriver + "' -ErrorAction SilentlyContinue");
            sb.AppendLine("  if (-not $drvObj) {");
            sb.AppendLine("    Write-Host 'LOI: Khong tim thay driver: " + safeDriver + " tren PC!' -ForegroundColor Red");
            sb.AppendLine("    Write-Host 'Cac driver dang co tren PC:' -ForegroundColor Yellow");
            sb.AppendLine("    Get-PrinterDriver | ForEach-Object { Write-Host ('  - ' + $_.Name) }");
            sb.AppendLine("    Write-Host 'Hay cai dung driver may in (Xprinter/Rongta...) giong Laptop tren PC roi thu lai!' -ForegroundColor Yellow");
            sb.AppendLine("    throw 'Thieu driver giong Laptop'");
            sb.AppendLine("  }");
            sb.AppendLine("  if (Get-Printer -Name '" + safeName + "' -ErrorAction SilentlyContinue) { Remove-Printer -Name '" + safeName + "' }");
            sb.AppendLine("  Add-Printer -Name '" + safeName + "' -DriverName $drvObj.Name -PortName '" + portName + "'");
            sb.AppendLine("  Write-Host ('-> Da tao may in: " + safeName + " (Driver: ' + $drvObj.Name + ')') -ForegroundColor Green");
            AppendPaperSyncPowerShell(sb, safeName, safePaper, paperWidthMm, paperHeightMm);
            sb.AppendLine("  Write-Host '   Ban da co the bam Ctrl+P tren PC va chon may in nay!' -ForegroundColor Green");
            sb.AppendLine("} catch {");
            sb.AppendLine("  Write-Host ('-> Loi: ' + $_.Exception.Message) -ForegroundColor Red");
            sb.AppendLine("}");
            sb.AppendLine("Write-Host 'Nhan phim bat ky de dong...'");
            sb.AppendLine("$null = $Host.UI.RawUI.ReadKey('NoEcho,IncludeKeyDown')");

            return RunElevatedPowerShell(sb.ToString(), out message);
        }

        public static bool SyncPcPrinterPaperSize(string printerName, string preferredPaperName, double paperWidthMm, double paperHeightMm, out string message)
        {
            if (string.IsNullOrEmpty(printerName)) printerName = "MayInNhiet_LAN";
            string safeName = EscapePsSingleQuoted(printerName.Trim());
            string safePaper = EscapePsSingleQuoted((preferredPaperName ?? "").Trim());

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("$ErrorActionPreference = 'Continue'");
            sb.AppendLine("Write-Host '=== DONG BO KHO GIAY CHO MAY IN: " + safeName + " ===' -ForegroundColor Cyan");
            sb.AppendLine("try {");
            sb.AppendLine("  if (-not (Get-Printer -Name '" + safeName + "' -ErrorAction SilentlyContinue)) { throw 'Khong tim thay may in " + safeName + " tren PC.' }");
            AppendPaperSyncPowerShell(sb, safeName, safePaper, paperWidthMm, paperHeightMm);
            sb.AppendLine("} catch {");
            sb.AppendLine("  Write-Host ('-> Loi: ' + $_.Exception.Message) -ForegroundColor Red");
            sb.AppendLine("}");
            sb.AppendLine("Write-Host 'Nhan phim bat ky de dong...'");
            sb.AppendLine("$null = $Host.UI.RawUI.ReadKey('NoEcho,IncludeKeyDown')");

            return RunElevatedPowerShell(sb.ToString(), out message);
        }

        private static void AppendPaperSyncPowerShell(StringBuilder sb, string safePrinterName, string safePaperName, double wMm, double hMm)
        {
            string wStr = wMm.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            string hStr = hMm.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            int wMicrons = (int)Math.Round(wMm * 1000.0);
            int hMicrons = (int)Math.Round(hMm * 1000.0);
            sb.AppendLine("  Add-Type -AssemblyName System.Drawing");
            sb.AppendLine("  $ps = New-Object System.Drawing.Printing.PrinterSettings");
            sb.AppendLine("  $ps.PrinterName = '" + safePrinterName + "'");
            sb.AppendLine("  $chosen = ''");
            if (!string.IsNullOrEmpty(safePaperName))
            {
                sb.AppendLine("  foreach ($p in $ps.PaperSizes) { if ($p.PaperName -eq '" + safePaperName + "') { $chosen = $p.PaperName; break } }");
            }
            if (wMm > 15 && hMm > 15)
            {
                sb.AppendLine("  if (-not $chosen) {");
                sb.AppendLine("    $bestDiff = 9999");
                sb.AppendLine("    foreach ($p in $ps.PaperSizes) {");
                sb.AppendLine("      $pw = $p.Width / 100.0 * 25.4");
                sb.AppendLine("      $ph = $p.Height / 100.0 * 25.4");
                sb.AppendLine("      $diff = [Math]::Abs($pw - " + wStr + ") + [Math]::Abs($ph - " + hStr + ")");
                sb.AppendLine("      if ($diff -le 4 -and $diff -lt $bestDiff) { $bestDiff = $diff; $chosen = $p.PaperName }");
                sb.AppendLine("    }");
                sb.AppendLine("  }");
            }
            // If exact form still not found, create a real Windows Print Server Form via winspool.drv AddFormW!
            if (!string.IsNullOrEmpty(safePaperName) && wMm > 15 && hMm > 15)
            {
                sb.AppendLine("  if (-not $chosen) {");
                sb.AppendLine("    Write-Host '-> Chua co kho " + safePaperName + " trong Windows. Dang tu tao Print Server Form (" + wStr + " x " + hStr + " mm)...' -ForegroundColor Cyan");
                sb.AppendLine("    try {");
                sb.AppendLine("      Add-Type -TypeDefinition @'");
                sb.AppendLine("using System;");
                sb.AppendLine("using System.Runtime.InteropServices;");
                sb.AppendLine("public static class HadoFormHelper {");
                sb.AppendLine("  [StructLayout(LayoutKind.Sequential)] public struct SIZEL { public int cx; public int cy; }");
                sb.AppendLine("  [StructLayout(LayoutKind.Sequential)] public struct RECTL { public int left; public int top; public int right; public int bottom; }");
                sb.AppendLine("  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct FORM_INFO_1 { public uint Flags; public string pName; public SIZEL Size; public RECTL ImageableArea; }");
                sb.AppendLine("  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct PRINTER_DEFAULTS { public IntPtr pDatatype; public IntPtr pDevMode; public uint DesiredAccess; }");
                sb.AppendLine("  [DllImport(\"winspool.drv\", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool OpenPrinter(string name, out IntPtr h, ref PRINTER_DEFAULTS pd);");
                sb.AppendLine("  [DllImport(\"winspool.drv\", SetLastError=true)] public static extern bool ClosePrinter(IntPtr h);");
                sb.AppendLine("  [DllImport(\"winspool.drv\", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool AddForm(IntPtr h, uint level, ref FORM_INFO_1 form);");
                sb.AppendLine("  [DllImport(\"winspool.drv\", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool DeleteForm(IntPtr h, string name);");
                sb.AppendLine("  public static bool EnsureForm(string printer, string formName, int wUm, int hUm) {");
                sb.AppendLine("    PRINTER_DEFAULTS pd = new PRINTER_DEFAULTS(); pd.DesiredAccess = 0x000F000C;");
                sb.AppendLine("    IntPtr h; if (!OpenPrinter(printer, out h, ref pd)) return false;");
                sb.AppendLine("    try {");
                sb.AppendLine("      DeleteForm(h, formName);");
                sb.AppendLine("      FORM_INFO_1 fi = new FORM_INFO_1(); fi.Flags = 0; fi.pName = formName;");
                sb.AppendLine("      fi.Size = new SIZEL { cx = wUm, cy = hUm };");
                sb.AppendLine("      fi.ImageableArea = new RECTL { left = 0, top = 0, right = wUm, bottom = hUm };");
                sb.AppendLine("      return AddForm(h, 1, ref fi);");
                sb.AppendLine("    } finally { ClosePrinter(h); }");
                sb.AppendLine("  }");
                sb.AppendLine("}");
                sb.AppendLine("'@ -ErrorAction Stop");
                sb.AppendLine("      if ([HadoFormHelper]::EnsureForm('" + safePrinterName + "', '" + safePaperName + "', " + wMicrons + ", " + hMicrons + ")) {");
                sb.AppendLine("        $chosen = '" + safePaperName + "'");
                sb.AppendLine("        Write-Host ('-> Da tao thanh cong kho giay Windows: ' + $chosen) -ForegroundColor Green");
                sb.AppendLine("      }");
                sb.AppendLine("    } catch { Write-Host ('   Khong tao duoc Form: ' + $_.Exception.Message) -ForegroundColor Yellow }");
                sb.AppendLine("  }");
            }
            sb.AppendLine("  if ($chosen) {");
            sb.AppendLine("    try {");
            sb.AppendLine("      Set-PrintConfiguration -PrinterName '" + safePrinterName + "' -PaperSize $chosen -ErrorAction Stop");
            sb.AppendLine("      Write-Host ('-> Da dat kho giay mac dinh: ' + $chosen) -ForegroundColor Green");
            sb.AppendLine("    } catch {");
            sb.AppendLine("      Write-Host ('-> Khong dat tu dong duoc kho ' + $chosen + ': ' + $_.Exception.Message) -ForegroundColor Yellow");
            sb.AppendLine("    }");
            sb.AppendLine("  } else {");
            sb.AppendLine("    Write-Host '-> Chua tim thay kho giay khop voi Laptop (" + safePaperName + " / " + wStr + "x" + hStr + " mm) trong driver PC.' -ForegroundColor Yellow");
            sb.AppendLine("    Write-Host '   Hay bam nut [Mo Printing Preferences] hoac [Device Settings] de chon dung kho (vd: 74 x 105 mm (A7))!' -ForegroundColor Yellow");
            sb.AppendLine("  }");
        }

        public static bool OpenPrinterPreferences(string printerName, out string message)
        {
            message = "";
            if (string.IsNullOrEmpty(printerName))
            {
                message = "Chưa có tên máy in.";
                return false;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("rundll32.exe", "printui.dll,PrintUIEntry /e /n \"" + printerName.Trim() + "\"");
                psi.UseShellExecute = true;
                Process.Start(psi);
                message = "Đang mở Printing Preferences của '" + printerName + "'.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Không mở được cài đặt máy in: " + ex.Message;
                return false;
            }
        }

        public static bool OpenPrinterProperties(string printerName, out string message)
        {
            message = "";
            if (string.IsNullOrEmpty(printerName))
            {
                message = "Chưa có tên máy in.";
                return false;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("rundll32.exe", "printui.dll,PrintUIEntry /p /n \"" + printerName.Trim() + "\"");
                psi.UseShellExecute = true;
                Process.Start(psi);
                message = "Đang mở Properties (Device Settings) của '" + printerName + "'.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Không mở được Properties máy in: " + ex.Message;
                return false;
            }
        }

        public static string GetStartupShortcutPath()
        {
            string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            return Path.Combine(startup, "HadoPrint.lnk");
        }

        public static bool IsAutoStartEnabled()
        {
            return File.Exists(GetStartupShortcutPath());
        }

        public static bool SetAutoStart(bool enable, out string message)
        {
            message = "";
            string lnk = GetStartupShortcutPath();
            try
            {
                if (!enable)
                {
                    if (File.Exists(lnk)) File.Delete(lnk);
                    message = "Đã tắt tự khởi động cùng Windows.";
                    return true;
                }

                string exePath = Application.ExecutablePath;
                string ps = "$ws = New-Object -ComObject WScript.Shell; " +
                            "$s = $ws.CreateShortcut('" + EscapePsSingleQuoted(lnk) + "'); " +
                            "$s.TargetPath = '" + EscapePsSingleQuoted(exePath) + "'; " +
                            "$s.WorkingDirectory = '" + EscapePsSingleQuoted(Path.GetDirectoryName(exePath)) + "'; " +
                            "$s.Arguments = '--tray'; " +
                            "$s.Save();";
                ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps.Replace("\"", "\\\"") + "\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                Process p = Process.Start(psi);
                if (p != null) p.WaitForExit(5000);
                message = File.Exists(lnk) ? "Đã bật tự khởi động cùng Windows (chạy ẩn dưới khay hệ thống)." : "Không tạo được lối tắt khởi động.";
                return File.Exists(lnk);
            }
            catch (Exception ex)
            {
                message = "Lỗi: " + ex.Message;
                return false;
            }
        }
    }
}
