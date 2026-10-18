using System.Net;
using System.Net.Sockets;
using Kronyx.Application.Notifications;
using Kronyx.Domain.Settings;
using Kronyx.Infrastructure.Notifications;

namespace Kronyx.Tests.Infrastructure;

public class SmtpEmailSenderTests
{
    private static SmtpAccount Account(int port, SmtpSecurity sec = SmtpSecurity.None) => new("127.0.0.1", port, sec, "u", "p", "Kronyx", "robo@exemplo.com");
    private static readonly EmailMessage Msg = new("a@b.com", "Assunto", "texto", "<p>html</p>");

    private static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    [Fact]
    public async Task ConnectionRefused_BecomesAClearMessage()
    {
        var ex = await Assert.ThrowsAsync<EmailSendException>(() => new SmtpEmailSender().SendAsync(Account(FreePort()), Msg));

        Assert.Contains("Não foi possível conectar", ex.Message);
    }

    [Fact]
    public async Task ServerThatIsNotSmtp_BecomesAClearMessage()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _ = Task.Run(async () =>
        {
            using var c = await listener.AcceptTcpClientAsync();
            await c.GetStream().WriteAsync("HTTP/1.1 400 Bad Request\r\n\r\n"u8.ToArray());
            await Task.Delay(500);
        });

        var ex = await Assert.ThrowsAsync<EmailSendException>(() => new SmtpEmailSender().SendAsync(Account(port), Msg));
        listener.Stop();

        Assert.True(ex.Message.Contains("SMTP") || ex.Message.Contains("conexão") || ex.Message.Contains("conectar"), ex.Message);
    }
}
