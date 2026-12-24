using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Galtrader.ClientGui;

public partial class MainWindow : Window
{
    private ServerConnection _conn;
    private CancellationTokenSource _connectCts;

    /// <summary>Connect to the address in the toolbar as soon as the window opens (off in tests).</summary>
    public bool AutoConnect { get; set; } = true;

    /// <summary>The terminal view, for tests and automation.</summary>
    public TerminalControl Terminal => Term;

    public MainWindow() : this(Array.Empty<string>()) { }

    public MainWindow(string[] args)
    {
        InitializeComponent();
        string address = args.Length > 0 ? args[0] : "localhost:6417";
        HostBox.Text = address;
        Term.KeyBytes += bytes => _conn?.Send(bytes);
        Term.FontSizeChanged += () => Dispatcher.UIThread.Post(() => { SizeToContent = SizeToContent.WidthAndHeight; });
        HostBox.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter) { e.Handled = true; _ = ConnectAsync(); }
        };
        Opened += (_, _) => { if (AutoConnect) _ = ConnectAsync(); };
        Closing += (_, _) => Disconnect("window closed");
    }

    private async Task ConnectAsync()
    {
        if (_conn is { IsOpen: true }) return;
        var (host, port) = ServerConnection.ParseAddress(HostBox.Text);
        HostBox.Text = $"{host}:{port}";
        SetStatus($"Connecting to {host}:{port} ...");
        ConnectButton.IsEnabled = false;
        _connectCts?.Cancel();
        _connectCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var conn = new ServerConnection();
        conn.DataReceived += text => Dispatcher.UIThread.Post(() => Term.Screen.Feed(text));
        conn.Closed += reason => Dispatcher.UIThread.Post(() => OnClosed(conn, reason));
        try
        {
            await conn.ConnectAsync(host, port, _connectCts.Token);
        }
        catch (Exception ex)
        {
            string why = ex is OperationCanceledException ? "timed out" : ex.Message;
            SetStatus($"Cannot connect to {host}:{port}: {why}");
            Term.Screen.Feed($"\r\nCannot connect to {host}:{port} - {why}\r\nStart Galtrader.Server first, or enter another host:port above and press Connect.\r\n");
            ConnectButton.IsEnabled = true;
            return;
        }
        _conn = conn;
        Term.Screen.Feed("\x1b[2J\x1b[H");
        SetStatus($"Connected to {host}:{port}");
        DisconnectButton.IsEnabled = true;
        Term.Focus();
    }

    private void OnClosed(ServerConnection conn, string reason)
    {
        if (!ReferenceEquals(conn, _conn)) return;
        _conn = null;
        SetStatus($"Disconnected ({reason}). Press Connect to play again.");
        Term.Screen.Feed($"\r\n\x1b[0m[Connection closed: {reason}]\r\n");
        ConnectButton.IsEnabled = true;
        DisconnectButton.IsEnabled = false;
    }

    private void Disconnect(string reason)
    {
        var c = _conn;
        _conn = null;
        c?.Close();
        if (c != null)
        {
            SetStatus($"Disconnected ({reason}).");
            ConnectButton.IsEnabled = true;
            DisconnectButton.IsEnabled = false;
        }
    }

    private void SetStatus(string text) => StatusText.Text = text;

    private void OnConnectClick(object sender, RoutedEventArgs e) => _ = ConnectAsync();

    private void OnDisconnectClick(object sender, RoutedEventArgs e) => Disconnect("disconnected by you");

    private void OnSmallerClick(object sender, RoutedEventArgs e) { Term.FontSize -= 1; Term.Focus(); }

    private void OnLargerClick(object sender, RoutedEventArgs e) { Term.FontSize += 1; Term.Focus(); }

    private async void OnPasteClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard == null) return;
            string text = await clipboard.TryGetTextAsync();
            Term.SendText(text);
        }
        catch
        {
            // clipboard unavailable: nothing to paste
        }
        Term.Focus();
    }
}
