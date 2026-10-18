using System.Net;
using System.Text;
using Kronyx.Application.Ai;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Settings;

namespace Kronyx.Application.Notifications;

public record DeliveryResult(bool Skipped, string? SkipReason, int Recipients, int Delivered, int Failed, string? Error);

/// <summary>Descobre quem assinou o tipo da alteração e envia o e-mail para cada signatário, registrando o resultado.</summary>
public class NotificationDelivery(INotificationRepository repository, IProjectNotificationSettingsRepository projectSettings, ISettingsRepository settings, IProjectRepository projects, ISecretProtector secrets, IEmailSender sender, TimeProvider clock)
{
    public async Task<DeliveryResult> DeliverAsync(ProjectNotification n, Guid? onlyGroup = null, bool isTest = false, CancellationToken ct = default)
    {
        var s = await settings.GetAsync(ct);
        if (!s.SmtpEnabled || s.SmtpHost.Length == 0 || s.SmtpFromEmail.Length == 0)
            return new(true, "O envio de e-mail está desativado nas configurações do sistema (Notificações).", 0, 0, 0, null);

        var direct = n.IsDirect;
        // Menções são avisos pessoais e testes de grupo são pedidos explícitos: só os avisos de grupo seguem a configuração do projeto.
        if (!direct && !isTest && await projectSettings.GetAsync(n.ProjectId, ct) is { } config && !config.Emits(n.Category))
            return new(true, config.EmailEnabled
                ? $"O tipo \"{CategoryLabels.Of(n.Category)}\" está desativado na configuração de notificação deste projeto."
                : "As notificações por e-mail deste projeto estão pausadas na configuração de notificação.", 0, 0, 0, null);
        var groups = direct ? [] : (await repository.ListGroupsAsync(n.ProjectId, ct))
            .Where(g => onlyGroup is { } id ? g.Id == id : g.Receives(n.Category)).ToList();
        var people = direct
            ? n.DirectTo!.GroupBy(m => m.Email).Select(x => (Email: x.Key, Name: x.First().Name, Groups: new List<string>())).ToList()
            : groups.SelectMany(g => g.Members.Select(m => (g, m)))
                .GroupBy(x => x.m.Email).Select(x => (Email: x.Key, Name: x.First().m.Name, Groups: x.Select(y => y.g.Name).Distinct().ToList())).ToList();
        if (people.Count == 0) return new(true, groups.Count == 0 ? "Nenhum grupo recebe este tipo de notificação." : "Os grupos não têm signatários.", 0, 0, 0, null);

        var project = await projects.GetByIdAsync(n.ProjectId, ct);
        var account = new SmtpAccount(s.SmtpHost, s.SmtpPort, s.SmtpSecurity, s.SmtpUsername,
            s.SmtpPasswordEncrypted is { Length: > 0 } p ? secrets.Unprotect(p) : null, s.SmtpFromName, s.SmtpFromEmail);
        var projectName = project?.Name ?? "Projeto";
        var subject = $"[{projectName}] {CategoryLabels.Of(n.Category)}: {n.Title}";

        int delivered = 0, failed = 0;
        string? firstError = null;
        foreach (var person in people)
        {
            var message = new EmailMessage(person.Email, subject, Text(projectName, n, person.Groups), Html(s.AppName, projectName, n, person.Name, person.Groups));
            try { await sender.SendAsync(account, message, ct); delivered++; }
            catch (EmailSendException e) { failed++; firstError ??= e.Message; }
        }

        await repository.AddLogAsync(NotificationLog.Create(n.ProjectId, clock.GetUtcNow().UtcDateTime, n.Category, n.Title,
            direct ? "Menção em comentário" : string.Join(", ", groups.Select(g => g.Name)), people.Count, delivered, failed, firstError, isTest), ct);
        return new(false, null, people.Count, delivered, failed, firstError);
    }

    private static string Text(string project, ProjectNotification n, IEnumerable<string> groups)
        => $"{project} — {CategoryLabels.Of(n.Category)}\n{n.Title}\nPor: {n.Actor}\n\n{string.Join("\n", n.Lines.Select(l => "• " + l))}\n\n{Reason(n, groups)}";

    private static string Reason(ProjectNotification n, IEnumerable<string> groups)
        => n.IsDirect ? "Você recebe este aviso porque foi mencionado(a) em um comentário." : $"Você recebe este aviso por participar de: {string.Join(", ", groups)}.";

    private static string Html(string app, string project, ProjectNotification n, string person, IEnumerable<string> groups)
    {
        static string E(string v) => WebUtility.HtmlEncode(v);
        var sb = new StringBuilder();
        sb.Append("<div style=\"font-family:Arial,Helvetica,sans-serif;max-width:560px;margin:auto;border:1px solid #e6ddcf;border-radius:14px;overflow:hidden\">");
        sb.Append($"<div style=\"background:linear-gradient(135deg,#43234a,#6e3f75);color:#fff;padding:18px 22px\"><div style=\"font-size:12px;opacity:.8;letter-spacing:.06em;text-transform:uppercase\">{E(app)} · {E(CategoryLabels.Of(n.Category))}</div>");
        sb.Append($"<div style=\"font-size:18px;font-weight:700;margin-top:4px\">{E(n.Title)}</div><div style=\"font-size:13px;opacity:.85;margin-top:2px\">Projeto: {E(project)}</div></div>");
        sb.Append("<div style=\"padding:18px 22px;color:#2b2622\">");
        if (person.Length > 0) sb.Append($"<p style=\"margin:0 0 10px\">Olá, {E(person)}.</p>");
        sb.Append($"<p style=\"margin:0 0 8px;font-size:13px;color:#6f6a64\">Alteração feita por <b>{E(n.Actor)}</b>:</p><ul style=\"margin:0;padding-left:18px;line-height:1.55\">");
        foreach (var line in n.Lines) sb.Append($"<li>{E(line)}</li>");
        sb.Append($"</ul></div><div style=\"padding:12px 22px;background:#faf7f2;font-size:12px;color:#8d8782\">{E(Reason(n, groups))}</div></div>");
        return sb.ToString();
    }
}
