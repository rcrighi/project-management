import type { GroupTestResult, NotificationGroup, NotificationGroupInput, NotificationGroupsData, NotificationLogEntry } from '@/domain/projectNotifications/ProjectNotifications'
import type { ProjectNotificationRepository } from '@/domain/projectNotifications/ProjectNotificationRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpProjectNotificationRepository implements ProjectNotificationRepository {
  constructor(private readonly http: HttpClient) {}

  private base = (projectId: string) => `/api/projects/${projectId}/notifications`

  list(projectId: string): Promise<NotificationGroupsData> {
    return this.http.request('GET', `${this.base(projectId)}/groups`)
  }

  create(projectId: string, input: NotificationGroupInput): Promise<NotificationGroup> {
    return this.http.request('POST', `${this.base(projectId)}/groups`, input)
  }

  update(projectId: string, id: string, input: NotificationGroupInput): Promise<NotificationGroup> {
    return this.http.request('PUT', `${this.base(projectId)}/groups/${id}`, input)
  }

  async remove(projectId: string, id: string): Promise<void> {
    await this.http.request('DELETE', `${this.base(projectId)}/groups/${id}`)
  }

  test(projectId: string, id: string): Promise<GroupTestResult> {
    return this.http.request('POST', `${this.base(projectId)}/groups/${id}/test`)
  }

  log(projectId: string): Promise<NotificationLogEntry[]> {
    return this.http.request('GET', `${this.base(projectId)}/log`)
  }
}
