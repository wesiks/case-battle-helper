using System;
using System.Drawing;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CaseBattleHelper.Models;
using CaseBattleHelper.Protection;

namespace CaseBattleHelper.Core;

public sealed class WebViewManager : IDisposable
{
    private readonly Action<DropItem> _onDropReceived;
    private readonly Action<string> _onStatusChanged;
    private readonly Action<string> _onLogMessage;

    private bool _initialized;
    private volatile bool _isDisposed;
    private CancellationTokenSource? _cts;
    private Task? _wsWorkerTask;

    public WebViewManager(Action<DropItem> onDropReceived, Action<string> onStatusChanged, Action<string> onLogMessage)
    {
        _onDropReceived = onDropReceived;
        _onStatusChanged = onStatusChanged;
        _onLogMessage = onLogMessage;
    }

    public void Attach(Control parent)
    {
        _ = parent;
        if (_initialized) return;
        _initialized = true;

        _cts = new CancellationTokenSource();
        _wsWorkerTask = Task.Run(() => WebSocketWorkerLoopAsync(_cts.Token));
    }

    private async Task WebSocketWorkerLoopAsync(CancellationToken ct)
    {
        _onStatusChanged("WS boot…");

        while (!ct.IsCancellationRequested && !_isDisposed)
        {
            ClientWebSocket? ws = null;
            try
            {
                ws = new ClientWebSocket();
                ws.Options.SetRequestHeader("Origin", VaultConfig.TargetOrigin);
                ws.Options.SetRequestHeader("User-Agent", VaultConfig.UserAgent);
                ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);

                _onStatusChanged("Подключение к WS…");
                _onLogMessage($"Подключение к {VaultConfig.WebSocketUrl}...");

                await ws.ConnectAsync(new Uri(VaultConfig.WebSocketUrl), ct);

                _onStatusChanged("WS live");
                _onLogMessage($"Подключено к {VaultConfig.WebSocketUrl}");

                var buffer = new byte[65536];
                while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    using var ms = new MemoryStream();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            try
                            {
                                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                            }
                            catch
                            {
                            }
                            break;
                        }
                        ms.Write(buffer, 0, result.Count);
                    }
                    while (!result.EndOfMessage);

                    if (result.MessageType == WebSocketMessageType.Close)
                        break;

                    string rawText = ms.TryGetBuffer(out ArraySegment<byte> segment)
                        ? Encoding.UTF8.GetString(segment)
                        : Encoding.UTF8.GetString(ms.ToArray());
                    ProcessIncomingPayload(rawText);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                if (_isDisposed || ct.IsCancellationRequested) break;
                _onStatusChanged("WS closed — reconnect…");
                _onLogMessage($"WS разрыв: {ex.Message}. Переподключение через 2с…");
            }
            finally
            {
                try
                {
                    ws?.Dispose();
                }
                catch
                {
                }
            }

            if (!_isDisposed && !ct.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(2000, ct);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private void ProcessIncomingPayload(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = text.Trim();

        while (text.EndsWith(" /", StringComparison.Ordinal) || text.EndsWith("/", StringComparison.Ordinal))
        {
            if (text.EndsWith(" /", StringComparison.Ordinal))
            {
                text = text.Substring(0, text.Length - 2).TrimEnd();
                continue;
            }
            if (text.Length <= 1 || text[text.Length - 1] != '/' || text[text.Length - 2] == '/')
                break;
            text = text.Substring(0, text.Length - 1).TrimEnd();
        }

        if (!text.StartsWith('{') && !text.StartsWith('['))
            return;

        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
                return;

            if (root.TryGetProperty("ol", out var olProp) && olProp.ValueKind == JsonValueKind.Number)
            {
                int online = olProp.GetInt32();
                _onStatusChanged($"WS live (Онлайн: {online:N0})");
            }

            if (root.TryGetProperty("ld", out var ldArray) && ldArray.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in ldArray.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object)
                    {
                        DropItem? drop = DropItem.Parse(item);
                        if (drop != null)
                        {
                            _onDropReceived(drop);
                        }
                    }
                }
            }
        }
        catch (JsonException ex)
        {
            _onLogMessage($"WS JSON ошибка: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        try
        {
            _cts?.Cancel();
        }
        catch
        {
        }

        try
        {
            _wsWorkerTask?.Wait(500);
        }
        catch
        {
        }

        try
        {
            _cts?.Dispose();
        }
        catch
        {
        }
    }
}
