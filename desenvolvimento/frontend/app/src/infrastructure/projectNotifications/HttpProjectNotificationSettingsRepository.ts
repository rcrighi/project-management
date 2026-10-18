import type { ProjectNotificationSettings, ProjectNotificationSettingsInput, TaskUpdateReminderResult, TaskUpdateReport } from '@/domain/projectNotifications/ProjectNotificationSettings'
import type { ProjectNotificationSettingsRepository } from '@/domain/projectNotifications/ProjectNotificationSettingsRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpProjectNotificationSettingsRepository implements ProjectNotificationSettingsRepository {
  constructor(private readonly http: HttpClient) {}

  get(projectId: string): Promise<ProjectNotificationSettings> {
    return this.http.request('GET', `/api/projects/${projectId}/notification-settings`)
  }
  save(projectId: string, input: ProjectNotificationSettingsInput): Promise<ProjectNotificationSettings> {
    return this.http.request('PUT', `/api/projects/${projectId}/notification-settings`, input)
  }
  taskUpdates(projectId: string, days: number | null): Promise<TaskUpdateReport> {
    return this.http.request('GET', `/api/projects/${projectId}/notification-settings/task-updates${days === null ? '' : `?days=${days}`}`)
  }
  sendTaskUpdateReminder(projectId: string): Promise<TaskUpdateReminderResult> {
    return this.http.request('POST', `/api/projects/${projectId}/notification-settings/task-updates/send`)
  }
}
