using System;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.IO.Pipes;
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace RpcAll;

public sealed class DiscordPipe : IDisposable
{
    private NamedPipeClientStream? pipe;
    private string? id;
    public async Task<bool> ConnectAsync(string applicationId)
    {
        if (pipe?.IsConnected == true && id == applicationId) return true;
        Dispose();
        for (int i = 0; i < 10; i++)
        {
            var candidate = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                using var timeout = new CancellationTokenSource(350);
                await candidate.ConnectAsync(timeout.Token);
                pipe = candidate;
                await WriteFrameAsync(0, JsonSerializer.Serialize(new { v = 1, client_id = applicationId }), timeout.Token);
                var response = await ReadFrameAsync(timeout.Token);
                using var doc = JsonDocument.Parse(response);
                if (!doc.RootElement.TryGetProperty("evt", out var evt) || evt.GetString() != "READY")
                    throw new IOException("Discord handshake rejected.");
                id = applicationId;
                return true;
            }
            catch { candidate.Dispose(); pipe = null; }
        }
        return false;
    }
    private async Task WriteFrameAsync(int op, string value, CancellationToken token)
    {
        if (pipe == null) throw new IOException("Not connected");
        byte[] body = Encoding.UTF8.GetBytes(value);
        byte[] header = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(header, op);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), body.Length);
        await pipe.WriteAsync(header, token);
        await pipe.WriteAsync(body, token);
        await pipe.FlushAsync(token);
    }
    private async Task<string> ReadFrameAsync(CancellationToken token)
    {
        if (pipe == null) throw new IOException("Not connected");
        while (true)
        {
            byte[] header = new byte[8];
            await pipe.ReadExactlyAsync(header, token);
            int op = BinaryPrimitives.ReadInt32LittleEndian(header);
            int length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
            if (length < 0 || length > 1024 * 1024) throw new IOException("Invalid frame");
            byte[] body = new byte[length];
            await pipe.ReadExactlyAsync(body, token);
            string json = Encoding.UTF8.GetString(body);
            if (op == 3) { await WriteFrameAsync(4, json, token); continue; }
            if (op != 1) throw new IOException("Discord closed connection");
            return json;
        }
    }
    public async Task SendAsync(string payload)
    {
        using var timeout = new CancellationTokenSource(3000);
        await WriteFrameAsync(1, payload, timeout.Token);
        // Discord may deliver events before the command response.
        using var request = JsonDocument.Parse(payload);
        string? nonce = request.RootElement.GetProperty("nonce").GetString();
        while (true)
        {
            using var response = JsonDocument.Parse(await ReadFrameAsync(timeout.Token));
            var root = response.RootElement;
            if (!root.TryGetProperty("nonce", out var n) || n.GetString() != nonce) continue;
            if (root.TryGetProperty("evt", out var evt) && evt.ValueKind == JsonValueKind.String && evt.GetString() == "ERROR")
                throw new IOException("Discord rejected activity");
            return;
        }
    }
    public async Task ClearAsync()
    {
        if (pipe?.IsConnected != true) return;
        await SendAsync(JsonSerializer.Serialize(new { cmd = "SET_ACTIVITY", args = new { pid = Environment.ProcessId, activity = (object?)null }, nonce = Guid.NewGuid().ToString() }));
    }
    public void Dispose() { pipe?.Dispose(); pipe = null; id = null; }
}
