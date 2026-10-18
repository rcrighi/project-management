import type { GroupTestResult, NotificationGroup, NotificationGroupInput, NotificationGroupsData, NotificationLogEntry } from './ProjectNotifications'

export interface ProjectNotificationRepository {
  list(projectId: string): Promise<NotificationGroupsData>
  create(projectId: string, input: NotificationGroupInput): Promise<NotificationGroup>
  update(projectId: string, id: string, input: NotificationGroupInput): Promise<NotificationGroup>
  remove(projectId: string, id: string): Promise<void>
  test(projectId: string, id: string): Promise<GroupTestResult>
  log(projectId: string): Promise<NotificationLogEntry[]>
}
