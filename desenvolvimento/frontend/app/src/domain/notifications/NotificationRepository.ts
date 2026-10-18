import type { NotificationSettings, NotificationSettingsInput, TestEmailResult } from './Notification'

export interface NotificationRepository {
  get(): Promise<NotificationSettings>
  save(input: NotificationSettingsInput): Promise<NotificationSettings>
  sendTest(input: NotificationSettingsInput, to: string): Promise<TestEmailResult>
}
