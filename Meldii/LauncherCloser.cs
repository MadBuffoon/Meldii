using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Meldii
{
    /// <summary>
    /// Closes a launcher that is already running the same script or program Meldii is about to start.
    /// Never closes Meldii or FirefallClient.exe.
    /// </summary>
    public static class LauncherCloser
    {
        public static void CloseExisting(string program, string arguments)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(program) || program.IndexOf("://", StringComparison.OrdinalIgnoreCase) >= 0)
                    return;

                string script = ScriptPath(program, arguments);
                if (!string.IsNullOrEmpty(script))
                {
                    CloseMatchingScripts(script);
                    return;
                }

                if (IsShellHost(program))
                    return;

                CloseMatchingProgram(program);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Close existing launcher: " + ex.Message);
            }
        }

        private static void CloseMatchingScripts(string script)
        {
            string[] hosts = { "powershell", "pwsh", "cmd" };
            foreach (string host in hosts)
            {
                Process[] processes;
                try
                {
                    processes = Process.GetProcessesByName(host);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Close existing launcher: " + ex.Message);
                    continue;
                }

                foreach (Process process in processes)
                {
                    try
                    {
                        if (IsProtected(process))
                            continue;
                        string commandLine = ProcessCommandLine.Read(process.Id);
                        if (!CommandLineHasScript(commandLine, script))
                            continue;
                        Debug.WriteLine("Closing existing launcher pid " + process.Id + ": " + commandLine);
                        CloseProcess(process);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("Close existing launcher: " + ex.Message);
                    }
                    finally
                    {
                        process.Dispose();
                    }
                }
            }
        }

        private static void CloseMatchingProgram(string program)
        {
            string name = Path.GetFileNameWithoutExtension(program);
            if (string.IsNullOrEmpty(name) || IsProtectedName(name))
                return;

            string full = program;
            try
            {
                if (File.Exists(program))
                    full = Path.GetFullPath(program);
            }
            catch (Exception)
            {
            }

            Process[] processes;
            try
            {
                processes = Process.GetProcessesByName(name);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Close existing launcher: " + ex.Message);
                return;
            }

            foreach (Process process in processes)
            {
                try
                {
                    if (IsProtected(process))
                        continue;
                    if (!ProgramMatches(process, full, name))
                        continue;
                    Debug.WriteLine("Closing existing program pid " + process.Id + " (" + name + ")");
                    CloseProcess(process);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Close existing launcher: " + ex.Message);
                }
                finally
                {
                    process.Dispose();
                }
            }
        }

        private static bool ProgramMatches(Process process, string fullPath, string name)
        {
            try
            {
                string running = process.MainModule == null ? "" : process.MainModule.FileName;
                if (!string.IsNullOrEmpty(running) && Path.IsPathRooted(fullPath))
                    return string.Equals(Path.GetFullPath(running), fullPath, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
            }

            return string.Equals(process.ProcessName, name, StringComparison.OrdinalIgnoreCase);
        }

        private static void CloseProcess(Process process)
        {
            try
            {
                process.CloseMainWindow();
                if (!process.WaitForExit(1500) && !process.HasExited)
                    process.Kill(true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Close existing launcher pid " + process.Id + ": " + ex.Message);
            }
        }

        private static bool IsProtected(Process process)
        {
            try
            {
                if (process.Id == Process.GetCurrentProcess().Id)
                    return true;
                return IsProtectedName(process.ProcessName);
            }
            catch (Exception)
            {
                return true;
            }
        }

        private static bool IsProtectedName(string name)
        {
            return string.Equals(name, "Meldii", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "FirefallClient", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsShellHost(string program)
        {
            string name = Path.GetFileNameWithoutExtension(program ?? "");
            return string.Equals(name, "powershell", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "pwsh", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "cmd", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "explorer", StringComparison.OrdinalIgnoreCase);
        }

        private static string ScriptPath(string program, string arguments)
        {
            string ext = Path.GetExtension(program ?? "");
            if (ext.Equals(".ps1", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".cmd", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".bat", StringComparison.OrdinalIgnoreCase))
                return program;

            string host = Path.GetFileNameWithoutExtension(program ?? "");
            if (string.Equals(host, "powershell", StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "pwsh", StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "cmd", StringComparison.OrdinalIgnoreCase))
                return ScriptFromArguments(arguments);

            return "";
        }

        private static string ScriptFromArguments(string arguments)
        {
            if (string.IsNullOrWhiteSpace(arguments))
                return "";

            int fileSwitch = arguments.IndexOf("-File", StringComparison.OrdinalIgnoreCase);
            string search = fileSwitch >= 0 ? arguments.Substring(fileSwitch + 5).Trim() : arguments.Trim();
            string token = FirstToken(search);
            if (LooksLikeScript(token))
                return token;

            foreach (string part in arguments.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string cleaned = part.Trim('"');
                if (LooksLikeScript(cleaned))
                    return cleaned;
            }
            return "";
        }

        private static string FirstToken(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            if (text[0] == '"')
            {
                int end = text.IndexOf('"', 1);
                if (end > 1)
                    return text.Substring(1, end - 1);
                return "";
            }
            int space = text.IndexOf(' ');
            return space < 0 ? text : text.Substring(0, space);
        }

        private static bool LooksLikeScript(string path)
        {
            if (string.IsNullOrEmpty(path))
                return false;
            string ext = Path.GetExtension(path);
            return ext.Equals(".ps1", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".cmd", StringComparison.OrdinalIgnoreCase)
                || ext.Equals(".bat", StringComparison.OrdinalIgnoreCase);
        }

        private static bool CommandLineHasScript(string commandLine, string script)
        {
            if (string.IsNullOrEmpty(commandLine) || string.IsNullOrEmpty(script))
                return false;

            string line = commandLine.Replace('/', '\\');
            string full = script.Replace('/', '\\');
            try
            {
                if (File.Exists(script) || Path.IsPathRooted(script))
                    full = Path.GetFullPath(script);
            }
            catch (Exception)
            {
            }

            if (line.IndexOf(full, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            string file = Path.GetFileName(script);
            return !string.IsNullOrEmpty(file) && line.IndexOf(file, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    internal static class ProcessCommandLine
    {
        private const int ProcessBasicInformation = 0;
        private const uint ProcessQueryInformation = 0x0400;
        private const uint ProcessVmRead = 0x0010;

        public static string Read(int processId)
        {
            IntPtr handle = IntPtr.Zero;
            try
            {
                handle = OpenProcess(ProcessQueryInformation | ProcessVmRead, false, processId);
                if (handle == IntPtr.Zero)
                    return "";

                var info = new ProcessBasicInformationData();
                int status = NtQueryInformationProcess(handle, ProcessBasicInformation, ref info, Marshal.SizeOf(typeof(ProcessBasicInformationData)), out _);
                if (status != 0 || info.PebBaseAddress == IntPtr.Zero)
                    return "";

                int parametersOffset = IntPtr.Size == 8 ? 0x20 : 0x10;
                IntPtr parameters = ReadPointer(handle, IntPtr.Add(info.PebBaseAddress, parametersOffset));
                if (parameters == IntPtr.Zero)
                    return "";

                int commandLineOffset = IntPtr.Size == 8 ? 0x70 : 0x40;
                return ReadUnicodeString(handle, IntPtr.Add(parameters, commandLineOffset));
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Read command line: " + ex.Message);
                return "";
            }
            finally
            {
                if (handle != IntPtr.Zero)
                    CloseHandle(handle);
            }
        }

        private static IntPtr ReadPointer(IntPtr handle, IntPtr address)
        {
            byte[] buffer = new byte[IntPtr.Size];
            if (!ReadProcessMemory(handle, address, buffer, buffer.Length, out _))
                return IntPtr.Zero;
            return IntPtr.Size == 8
                ? new IntPtr(BitConverter.ToInt64(buffer, 0))
                : new IntPtr(BitConverter.ToInt32(buffer, 0));
        }

        private static string ReadUnicodeString(IntPtr handle, IntPtr address)
        {
            int size = IntPtr.Size == 8 ? 16 : 8;
            byte[] header = new byte[size];
            if (!ReadProcessMemory(handle, address, header, header.Length, out _))
                return "";

            ushort length = BitConverter.ToUInt16(header, 0);
            IntPtr buffer = IntPtr.Size == 8
                ? new IntPtr(BitConverter.ToInt64(header, 8))
                : new IntPtr(BitConverter.ToInt32(header, 4));
            if (length == 0 || buffer == IntPtr.Zero)
                return "";

            byte[] text = new byte[length];
            if (!ReadProcessMemory(handle, buffer, text, text.Length, out _))
                return "";
            return Encoding.Unicode.GetString(text);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessBasicInformationData
        {
            public IntPtr Reserved1;
            public IntPtr PebBaseAddress;
            public IntPtr Reserved2_0;
            public IntPtr Reserved2_1;
            public IntPtr UniqueProcessId;
            public IntPtr Reserved3;
        }

        [DllImport("ntdll.dll")]
        private static extern int NtQueryInformationProcess(IntPtr processHandle, int processInformationClass, ref ProcessBasicInformationData processInformation, int processInformationLength, out int returnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint processAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(IntPtr processHandle, IntPtr baseAddress, byte[] buffer, int size, out IntPtr bytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
