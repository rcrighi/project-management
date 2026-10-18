import {
  validateGroup, type GroupTestResult, type NotificationGroup, type NotificationGroupInput, type NotificationGroupsData, type NotificationLogEntry,
} from '@/domain/projectNotifications/ProjectNotifications'
import type { ProjectNotificationRepository } from '@/domain/projectNotifications/ProjectNotificationRepository'

export class ListNotificationGroups {
  constructor(private readonly repository: ProjectNotificationRepository) {}
  async execute(projectId: string): Promise<NotificationGroupsData> {
    const data = await this.repository.list(projectId)
    return { groups: data?.groups ?? [], emailEnabled: !!data?.emailEnabled }
  }
}

export class SaveNotificationGroup {
  constructor(private readonly repository: ProjectNotificationRepository) {}
  /** Cria quando `id` é nulo; caso contrário atualiza. */
  execute(projectId: string, id: string | null, input: NotificationGroupInput): Promise<NotificationGroup> {
    const valid = validateGroup(input)
    return id ? this.repository.update(projectId, id, valid) : this.repository.create(projectId, valid)
  }
}

export class DeleteNotificationGroup {
  constructor(private readonly repository: ProjectNotificationRepository) {}
  execute(projectId: string, id: string): Promise<void> {
    return this.repository.remove(projectId, id)
  }
}

export class TestNotificationGroup {
  constructor(private readonly repository: ProjectNotificationRepository) {}
  execute(projectId: string, id: string): Promise<GroupTestResult> {
    return this.repository.test(projectId, id)
  }
}

export class ListNotificationLog {
  constructor(private readonly repository: ProjectNotificationRepository) {}
  async execute(projectId: string): Promise<NotificationLogEntry[]> {
    const log = await this.repository.log(projectId)
    return Array.isArray(log) ? log : []
  }
}
