using Kronyx.Domain.Ai;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Calendars;
using Kronyx.Domain.Attachments;
using Kronyx.Domain.Checklists;
using Kronyx.Domain.Comments;
using Kronyx.Domain.Customers;
using Kronyx.Domain.Boards;
using Kronyx.Domain.Progress;
using Kronyx.Domain.Impacts;
using Kronyx.Domain.Mentions;
using Kronyx.Domain.Expenses;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Resources;
using Kronyx.Domain.Schedules;
using Kronyx.Domain.Settings;
using Kronyx.Domain.Templates;
using Kronyx.Domain.SourceControl;
using Kronyx.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<NotificationGroup> NotificationGroups => Set<NotificationGroup>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();
    public DbSet<ProjectNotificationSettings> ProjectNotificationSettings => Set<ProjectNotificationSettings>();
    public DbSet<ProjectExpense> ProjectExpenses => Set<ProjectExpense>();
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<ProjectCalendar> ProjectCalendars => Set<ProjectCalendar>();
    public DbSet<CalendarEvent> CalendarEvents => Set<CalendarEvent>();
    public DbSet<User> Users => Set<User>();
    public DbSet<SystemSettings> SystemSettings => Set<SystemSettings>();
    public DbSet<SsoProvider> SsoProviders => Set<SsoProvider>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectTemplate> ProjectTemplates => Set<ProjectTemplate>();
    public DbSet<ProjectGroup> ProjectGroups => Set<ProjectGroup>();
    public DbSet<ScheduleTask> ScheduleTasks => Set<ScheduleTask>();
    public DbSet<BoardColumn> BoardColumns => Set<BoardColumn>();
    public DbSet<ProgressSnapshot> ProgressSnapshots => Set<ProgressSnapshot>();
    public DbSet<TaskImpact> TaskImpacts => Set<TaskImpact>();
    public DbSet<ImpactReason> ImpactReasons => Set<ImpactReason>();
    public DbSet<UserNotification> UserNotifications => Set<UserNotification>();
    public DbSet<TaskComment> TaskComments => Set<TaskComment>();
    public DbSet<TaskAttachment> TaskAttachments => Set<TaskAttachment>();
    public DbSet<ChecklistItem> ChecklistItems => Set<ChecklistItem>();
    public DbSet<AiAccount> AiAccounts => Set<AiAccount>();
    public DbSet<ScmConnection> ScmConnections => Set<ScmConnection>();
    public DbSet<TaskAuditEntry> TaskAudit => Set<TaskAuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
