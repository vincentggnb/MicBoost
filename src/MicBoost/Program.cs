using System.Drawing;
using System.Windows.Forms;

namespace MicBoost;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.Run(new MainForm());
    }

    public static Icon AppIcon
    {
        get
        {
            using var stream = typeof(Program).Assembly.GetManifestResourceStream("MicBoost.Resources.MicBoost.ico");
            return stream != null ? new Icon(stream) : SystemIcons.Application;
        }
    }
}
