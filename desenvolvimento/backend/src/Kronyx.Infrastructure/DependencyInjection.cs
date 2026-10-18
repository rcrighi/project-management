using Kronyx.Application.Ai;
using Kronyx.Application.Ai.Assistant;
using Kronyx.Application.Ai.Repository;
using Kronyx.Application.Auth;
using Kronyx.Application.Notifications;
using Kronyx.Application.SourceControl;
using Kronyx.Domain.Ai;
using Kronyx.Domain.Alerts;
using Kronyx.Infrastructure.Alerts;
using Kronyx.Domain.Customers;
using Kronyx.Domain.Boards;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Comments;
using Kronyx.Domain.Impacts;
using Kronyx.Domain.Progress;
using Kronyx.Domain.Expenses;
using Kronyx.Infrastructure.Expenses;
using Kronyx.Domain.Mentions;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Resources;
using Kronyx.Infrastructure.Resources;
using Kronyx.Domain.Schedules;
using Kronyx.Domain.Settings;
using Kronyx.Domain.SourceControl;
using Kronyx.Domain.Users;
using Kronyx.Infrastructure.Ai;
using Kronyx.Infrastructure.Auth;
using Kronyx.Infrastructure.Boards;
using Kronyx.Infrastructure.Customers;
using Kronyx.Infrastructure.Audit;
using Kronyx.Infrastructure.Comments;
using Kronyx.Infrastructure.Impacts;
using Kronyx.Infrastructure.Persistence;
using Kronyx.Infrastructure.Progress;
using Kronyx.Infrastructure.Mentions;
using Kronyx.Infrastructure.Notifications;
using Kronyx.Infrastructure.Projects;
using Kronyx.Infrastructure.Schedules;
using Kronyx.Infrastructure.Settings;
using Kronyx.Infrastructure.SourceControl;
using Kronyx.Infrastructure.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kronyx.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<AppDbContext>(o => o.UseNpgsql(config.GetConnectionString("Default")));
        services.Configure<JwtOptions>(config.GetSection(JwtOptions.Section));
        services.AddScoped<IAlertRepository, AlertRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IProjectNotificationSettingsRepository, ProjectNotificationSettingsRepository>();
        services.AddScoped<IExpenseRepository, ExpenseRepository>();
        services.AddScoped<IResourceRepository, ResourceRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISettingsRepository, SettingsRepository>();
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddScoped<IScheduleRepository, ScheduleRepository>();
        services.AddScoped<IBoardRepository, BoardRepository>();
        services.AddScoped<IProgressRepository, ProgressRepository>();
        services.AddScoped<IImpactRepository, ImpactRepository>();
        services.AddScoped<ICommentRepository, CommentRepository>();
        services.AddScoped<IUserNotificationRepository, UserNotificationRepository>();
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<IAiAccountRepository, AiAccountRepository>();
        services.AddScoped<IScmConnectionRepository, ScmConnectionRepository>();
        services.AddSingleton<IScmConnectionTester, HttpScmConnectionTester>();
        services.AddSingleton<IScmActivityClient, HttpScmActivityClient>();
        services.AddSingleton<IScmSecurityClient, HttpScmSecurityClient>();
        services.AddSingleton<IScmContentClient, HttpScmContentClient>();
        services.AddSingleton<ISecretProtector, AesSecretProtector>();
        services.AddSingleton<AiCliTools>();
        services.AddSingleton<IAiCompletion, AiCompletionClient>();
        services.AddSingleton<IAiCliLogin, CliLoginManager>();
        services.AddSingleton<IAiConnectionTester, HttpAiConnectionTester>();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        return services;
    }
}
