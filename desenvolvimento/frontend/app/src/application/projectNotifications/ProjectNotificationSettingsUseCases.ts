import { TASK_UPDATE_LIMITS, validateProjectNotificationSettings, type ProjectNotificationSettings, type ProjectNotificationSettingsInput, type TaskUpdateReminderResult, type TaskUpdateReport } from '@/domain/projectNotifications/ProjectNotificationSettings'
import { DomainError } from '@/domain/shared/DomainError'
import type { ProjectNotificationSettingsRepository } from '@/domain/projectNotifications/ProjectNotificationSettingsRepository'
import { LF } from '../../domain/shared/Localization'

export class GetProjectNotificationSettings {
  constructor(private readonly repository: ProjectNotificationSettingsRepository) {}
  execute(projectId: string): Promise<ProjectNotificationSettings> {
    return this.repository.get(projectId)
  }
}

export class SaveProjectNotificationSettings {
  constructor(private readonly repository: ProjectNotificationSettingsRepository) {}
  execute(projectId: string, input: ProjectNotificationSettingsInput): Promise<ProjectNotificationSettings> {
    return this.repository.save(projectId, validateProjectNotificationSettings(input))
  }
}

export class GetTaskUpdates {
  constructor(private readonly repository: ProjectNotificationSettingsRepository) {}
  execute(projectId: string, days: number | null): Promise<TaskUpdateReport> {
    if (days !== null && (!Number.isInteger(days) || days < TASK_UPDATE_LIMITS.min || days > TASK_UPDATE_LIMITS.max))
      throw new DomainError(LF('Os dias úteis devem estar entre {min} e {max}.', { min: TASK_UPDATE_LIMITS.min, max: TASK_UPDATE_LIMITS.max }))
    return this.repository.taskUpdates(projectId, days)
  }
}

export class SendTaskUpdateReminder {
  constructor(private readonly repository: ProjectNotificationSettingsRepository) {}
  execute(projectId: string): Promise<TaskUpdateReminderResult> {
    return this.repository.sendTaskUpdateReminder(projectId)
  }
}
