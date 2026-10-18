namespace Kronyx.Application.Schedules;

public record ProgressPointResponse(DateOnly Date, int PercentComplete, int TotalTasks, int DoneTasks);
