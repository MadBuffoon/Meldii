using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace Meldii
{
    public partial class App : Application
    {
        public App()
        {
            AppDomain.CurrentDomain.UnhandledException += DomainUnhandledException;
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            Statics.LaunchArgs = e.Args == null ? "" : string.Join(" ", e.Args);
            base.OnStartup(e);
        }

        private void DomainUnhandledException(object sender, UnhandledExceptionEventArgs args)
        {
            var ex = args.ExceptionObject as Exception;
            if (ex != null)
                WriteErrorFile("Meldii Errors make Arkii sad.txt", ex);
        }

        public void Application_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            WriteErrorFile("Meldii Crash more tears.txt", e.Exception);
            MessageBox.Show("Meldii has encountered an error. Please check the exception logs.", "Error");
            e.Handled = true;
        }

        public static void WriteErrorFile(string fileName, Exception ex)
        {
            try
            {
                File.WriteAllText(fileName, FormatException(ex));
            }
            catch (Exception)
            {
            }
        }

        public static string FormatException(Exception ex)
        {
            var sep = "---------------------------------------------------------";
            var ret = new StringBuilder();
            var cur = ex;
            int num = 1;
            while (cur != null)
            {
                ret.AppendFormat("\r\n\r\n{0} - Exception\r\n{1}", num.ToString(), sep);
                ret.AppendFormat("\r\n.NET Runtime Version: {0}", Environment.Version.ToString());
                ret.AppendFormat("\r\nOS: {0}", Environment.OSVersion.ToString());
                ret.AppendFormat("\r\nType: {0}", cur.GetType().FullName);

                var ignore = new[] { "InnerException", "StackTrace", "Data", "HelpLink" };
                foreach (var property in cur.GetType().GetProperties())
                {
                    if (ignore.Any(x => property.Name.Contains(x)))
                        continue;

                    object val = null;
                    try
                    {
                        val = property.GetValue(cur, null);
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    if (val == null)
                        ret.AppendFormat("\r\n{0}: NULL", property.Name);
                    else
                        ret.AppendFormat("\r\n{0}: {1}", property.Name, val);
                }

                if (cur.StackTrace != null)
                {
                    ret.AppendFormat("\r\n\r\nStackTrace\r\n{0}", sep);
                    ret.AppendFormat("\r\n{0}", cur.StackTrace);
                }

                cur = cur.InnerException;
                ++num;
            }

            return ret.ToString();
        }
    }
}
