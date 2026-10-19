using Kronyx.Application.Ai;
using Kronyx.Application.Ai.Assistant;
using Kronyx.Application.Ai.Repository;
using Kronyx.Application.Alerts;
using Kronyx.Application.Audit;
using Kronyx.Application.Auth;
using Kronyx.Application.Boards;
using Kronyx.Application.Calendars;
using Kronyx.Application.Customers;
using Kronyx.Application.Attachments;
using Kronyx.Application.Checklists;
using Kronyx.Application.Comments;
using Kronyx.Application.Impacts;
using Kronyx.Application.Mentions;
using Kronyx.Application.Expenses;
using Kronyx.Application.Notifications;
using Kronyx.Application.Projects;
using Kronyx.Application.Resources;
using Kronyx.Application.Schedules;
using Kronyx.Application.Settings;
using Kronyx.Application.SourceControl;
using Kronyx.Application.Templates;
using Microsoft.Extensions.DependencyInjection;

namespace Kronyx.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
        => services
            .AddScoped<IAlertService, AlertService>()
            .AddScoped<ICustomerService, CustomerService>()
            .AddSingleton<NotificationQueue>()
            .AddSingleton<INotificationPublisher, QueueNotificationPublisher>()
            .AddScoped<NotificationDelivery>()
            .AddScoped<INotificationGroupService, NotificationGroupService>()
            .AddScoped<INotificationSettingsService, NotificationSettingsService>()
            .AddScoped<IProjectNotificationSettingsService, ProjectNotificationSettingsService>()
            .AddScoped<ITaskUpdateReminderService, TaskUpdateReminderService>()
            .AddScoped<IExpenseService, ExpenseService>()
            .AddScoped<IResourceService, ResourceService>()
            .AddScoped<ICalendarService, CalendarService>()
            .AddScoped<ICalendarProvider, CalendarProvider>()
            .AddScoped<IAuthService, AuthService>()
            .AddScoped<ISettingsService, SettingsService>()
            .AddScoped<IProjectService, ProjectService>()
            .AddScoped<IProjectTemplateService, ProjectTemplateService>()
            .AddScoped<IScheduleService, ScheduleService>()
            .AddScoped<IBoardService, BoardService>()
            .AddScoped<IProgressService, ProgressService>()
            .AddScoped<IImpactService, ImpactService>()
            .AddScoped<IMentionService, MentionService>()
            .AddScoped<ICommentService, CommentService>()
            .AddScoped<IAttachmentService, AttachmentService>()
            .AddScoped<IChecklistService, ChecklistService>()
            .AddScoped<AttachmentCleaner>()
            .AddScoped<IAuditService, AuditService>()
            .AddScoped<IAiAccountService, AiAccountService>()
            .AddScoped<IScmConnectionService, ScmConnectionService>()
            .AddScoped<IRepositoryActivityService, RepositoryActivityService>()
            .AddScoped<IRepositoryVulnerabilityService, RepositoryVulnerabilityService>()
            .AddScoped<ProjectContextBuilder>()
            .AddScoped<RepositoryContextBuilder>()
            .AddScoped<IAiAssistantService, AiAssistantService>();
}
