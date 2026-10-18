import type { ProjectNotificationSettings, ProjectNotificationSettingsInput, TaskUpdateReminderResult, TaskUpdateReport } from './ProjectNotificationSettings'

export interface ProjectNotificationSettingsRepository {
  get(projectId: string): Promise<ProjectNotificationSettings>
  save(projectId: string, input: ProjectNotificationSettingsInput): Promise<ProjectNotificationSettings>
  /** Atividades sem atualização hoje; `days` simula outro limite (nulo usa o salvo). */
  taskUpdates(projectId: string, days: number | null): Promise<TaskUpdateReport>
  /** Envia agora o lembrete aos grupos do projeto (teste). */
  sendTaskUpdateReminder(projectId: string): Promise<TaskUpdateReminderResult>
}
