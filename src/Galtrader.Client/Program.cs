using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

namespace Galtrader.Client;

/// <summary>
/// A thin terminal for the Galactic Trader server: forwards keystrokes, renders the
/// server's ANSI output. Usage: Galtrader.Client [host[:port]]   (default localhost:6417)
/// </summary>
public static class Program
{
    private static volatile bool _done;

    public static int Main(string[] args)
    {
        string host = "localhost";
        int port = 6417;
        if (args.Length > 0 && args[0] != "-h" && args[0] != "--help")
        {
            var a = args[0];
            int colon = a.LastIndexOf(':');
            if (colon > 0 && int.TryParse(a[(colon + 1)..], out var p)) { host = a[..colon]; port = p; }
            else host = a;
        }
        else if (args.Length > 0)
        {
            Console.WriteLine("Galtrader.Client [host[:port]]");
            return 0;
        }

        PrepareConsole();
        TcpClient client;
        try
        {
            client = new TcpClient();
            client.Connect(host, port);
            client.NoDelay = true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Cannot connect to {host}:{port} - {ex.Message}");
            Console.WriteLine("Start Galtrader.Server first, or pass host:port on the command line.");
            return 1;
        }
        var stream = client.GetStream();
        stream.Write(Encoding.ASCII.GetBytes("GTCLIENT 1\r\n"));

        var rx = new Thread(() => ReceiveLoop(stream)) { IsBackground = true, Name = "rx" };
        rx.Start();

        var stdout = Console.OpenStandardOutput();
        try
        {
            while (!_done)
            {
                if (!Console.KeyAvailable)
                {
                    Thread.Sleep(15);
                    continue;
                }
                var key = Console.ReadKey(true);
                byte[] bytes = MapKey(key);
                if (bytes == null) continue;
                stream.Write(bytes, 0, bytes.Length);
            }
        }
        catch (Exception)
        {
            // connection gone
        }
        Thread.Sleep(200);
        Console.Out.Write("\x1b[0m\r\n");
        Console.Out.Flush();
        try { client.Close(); } catch { }
        Console.WriteLine("Connection closed.");
        return 0;
    }

    private static byte[] MapKey(ConsoleKeyInfo key)
    {
        bool ctrl = (key.Modifiers & ConsoleModifiers.Control) != 0;
        if (ctrl)
        {
            switch (key.Key)
            {
                case ConsoleKey.C: return new byte[] { 3 };
                case ConsoleKey.W: return new byte[] { 23 };
                case ConsoleKey.L: return new byte[] { 12 };
            }
        }
        switch (key.Key)
        {
            case ConsoleKey.Enter: return new byte[] { 13 };
            case ConsoleKey.Backspace: return new byte[] { 127 };
            case ConsoleKey.Escape:
            case ConsoleKey.UpArrow:
            case ConsoleKey.DownArrow:
            case ConsoleKey.LeftArrow:
            case ConsoleKey.RightArrow:
            case ConsoleKey.Home:
            case ConsoleKey.End:
            case ConsoleKey.PageUp:
            case ConsoleKey.PageDown:
            case ConsoleKey.Insert:
            case ConsoleKey.Delete:
            case ConsoleKey.Tab:
                return null;
        }
        char ch = key.KeyChar;
        if (ch == 0 || ch > 126 || ch < 32) return null;
        return new[] { (byte)ch };
    }

    private static void ReceiveLoop(NetworkStream stream)
    {
        var buf = new byte[8192];
        var decoder = Encoding.UTF8.GetDecoder();
        var chars = new char[8192];
        var stdout = Console.Out;
        try
        {
            while (true)
            {
                int n = stream.Read(buf, 0, buf.Length);
                if (n <= 0) break;
                int c = decoder.GetChars(buf, 0, n, chars, 0);
                stdout.Write(chars, 0, c);
                stdout.Flush();
            }
        }
        catch (Exception) { }
        _done = true;
    }

    // ---- console setup ----
    private const int STD_OUTPUT_HANDLE = -11;
    private const uint ENABLE_VIRTUAL_TERMINAL_PROCESSING = 0x0004;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int nStdHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetConsoleMode(IntPtr hConsoleHandle, out uint lpMode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetConsoleMode(IntPtr hConsoleHandle, uint dwMode);

    private static void PrepareConsole()
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        Console.TreatControlCAsInput = true;
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            try
            {
                var h = GetStdHandle(STD_OUTPUT_HANDLE);
                if (GetConsoleMode(h, out var mode)) SetConsoleMode(h, mode | ENABLE_VIRTUAL_TERMINAL_PROCESSING);
            }
            catch { }
            try
            {
                if (Console.WindowWidth < 80 || Console.WindowHeight < 25)
                {
#pragma warning disable CA1416
                    Console.SetWindowSize(Math.Max(80, Console.WindowWidth), Math.Max(25, Console.WindowHeight));
#pragma warning restore CA1416
                }
            }
            catch { }
        }
        Console.Title = "Galactic Trader";
        Console.Write("\x1b[2J\x1b[H");
    }
}
