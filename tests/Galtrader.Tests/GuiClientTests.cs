using System.Net;
using System.Net.Sockets;
using System.Text;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Galtrader.ClientGui;
using Galtrader.Core;
using Galtrader.Tests;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(GuiTestApp))]

namespace Galtrader.Tests;

/// <summary>Headless Avalonia with real (Skia) drawing so rendered frames can be inspected.</summary>
public class GuiTestApp
{
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public class GuiClientTests
{
    /// <summary>Plays the opening of a game and returns everything the server wrote.</summary>
    private static string CaptureGameOutput()
    {
        var cfg = new GameConfig { NumPlanets = 40, LockWaitSeconds = 5, MaxPlayers = 16 };
        var store = new GalaxyStore(cfg, Path.Combine(Path.GetTempPath(), "gt-test-" + Guid.NewGuid() + ".json"));
        store.BigBang(new Random(42));
        var term = new ScriptedTerminal();
        term.TypeLine("GUI");
        term.TypeLine("y");
        term.TypeLine("");
        term.TypeLine("");
        var session = new GameSession(store, term, new SessionRegistry(), _ => { }) { FastMode = true };
        session.Disp.IdlePollMs = 20;
        string snapshot = null;
        term.OnEmpty = () =>
        {
            switch (session.Disp.LastPrompt)
            {
                case null: return null;
                case "--More--": return " ";
                case "Enter your name, Commander> ": return "Tester\r";
                case "Ship to purchase> ": return "2\r";
                case "Your Offer> (0 to abort) ": return "200000\r";
                case "Buy it? (y/n)": return "y\r";
                case "REALLY QUIT? (Y/N) ": return "y\r";
                case "MAIN> ":
                    if (snapshot == null) { snapshot = term.Output; return "c\r"; }
                    term.Close();
                    return null;
                default: return "\r";
            }
        };
        try { session.Run(); } catch (DisconnectedException) { }
        Assert.NotNull(snapshot);
        return snapshot;
    }

    [AvaloniaFact]
    public void WindowRendersTheGameScreen()
    {
        string ansi = CaptureGameOutput();
        var window = new MainWindow(new[] { "localhost:6417" }) { AutoConnect = false };
        window.Show();
        window.Terminal.Screen.Feed(ansi);
        Dispatcher.UIThread.RunJobs();

        // the emulator shows the main menu screen ...
        string text = window.Terminal.Screen.ScreenText();
        Assert.Contains("MAIN>", text);
        Assert.Contains("Energy:", text);

        // ... and the window is at least as large as the 80x24 grid
        var size = window.Terminal.PreferredSize;
        Assert.True(window.Bounds.Width >= size.Width - 1, $"window width {window.Bounds.Width} < {size.Width}");
        Assert.True(window.Bounds.Height >= size.Height - 1, $"window height {window.Bounds.Height} < {size.Height}");

        // render a frame; set GT_GUI_SNAPSHOT to a .png path to look at it
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        Assert.True(frame.PixelSize.Width > 600 && frame.PixelSize.Height > 400);
        var path = Environment.GetEnvironmentVariable("GT_GUI_SNAPSHOT");
        if (!string.IsNullOrEmpty(path)) frame.Save(path);
        window.Close();
    }

    [AvaloniaFact]
    public void FontSizeChangesResizeTheGrid()
    {
        var window = new MainWindow(Array.Empty<string>()) { AutoConnect = false };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var before = window.Terminal.PreferredSize;
        window.Terminal.FontSize += 4;
        Dispatcher.UIThread.RunJobs();
        var after = window.Terminal.PreferredSize;
        Assert.True(after.Width > before.Width && after.Height > before.Height);
        window.Terminal.FontSize = TerminalControl.MinFontSize - 10;
        Assert.Equal(TerminalControl.MinFontSize, window.Terminal.FontSize);
        window.Close();
    }

    [Fact]
    public void AddressParsingDefaultsThePort()
    {
        Assert.Equal(("localhost", 6417), ServerConnection.ParseAddress(""));
        Assert.Equal(("myhost", 6417), ServerConnection.ParseAddress(" myhost "));
        Assert.Equal(("myhost", 7000), ServerConnection.ParseAddress("myhost:7000"));
        Assert.Equal(("192.168.1.5", 6417), ServerConnection.ParseAddress("192.168.1.5"));
        Assert.Equal(("myhost:abc", 6417), ServerConnection.ParseAddress("myhost:abc"));
    }

    [Fact]
    public async Task ConnectionSendsHelloAndDeliversServerText()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var received = new TaskCompletionSource<string>();
        string closedReason = null;
        var closed = new TaskCompletionSource<bool>();

        var serverTask = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            var stream = client.GetStream();
            var buf = new byte[64];
            var sb = new StringBuilder();
            while (!sb.ToString().Contains("\r\n"))
            {
                int n = await stream.ReadAsync(buf);
                if (n <= 0) break;
                sb.Append(Encoding.ASCII.GetString(buf, 0, n));
            }
            string hello = sb.ToString();
            await stream.WriteAsync(Encoding.UTF8.GetBytes("\x1b[2J\x1b[1;1HTrader ID> "));
            // wait for one keystroke from the client, then hang up
            int k = stream.ReadByte();
            return (hello, k);
        });

        var conn = new ServerConnection();
        conn.DataReceived += t => received.TrySetResult(t);
        conn.Closed += r => { closedReason = r; closed.TrySetResult(true); };
        await conn.ConnectAsync("127.0.0.1", port, CancellationToken.None);
        string text = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Contains("Trader ID>", text);
        conn.Send(new byte[] { (byte)'a' });
        var (hello, key) = await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("GTCLIENT 1\r\n", hello);
        Assert.Equal('a', key);
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.NotNull(closedReason);
        Assert.False(conn.IsOpen);
        listener.Stop();
    }
}
