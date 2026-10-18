import {
  DEFAULT_NOTIFICATION_SETTINGS, validateNotificationSettings, validateTestRecipient,
  type NotificationSettings, type NotificationSettingsInput, type TestEmailResult,
} from '@/domain/notifications/Notification'
import type { NotificationRepository } from '@/domain/notifications/NotificationRepository'

export class GetNotificationSettings {
  constructor(private readonly repository: NotificationRepository) {}
  async execute(): Promise<NotificationSettings> {
    return { ...DEFAULT_NOTIFICATION_SETTINGS, ...(await this.repository.get()) }
  }
}

export class SaveNotificationSettings {
  constructor(private readonly repository: NotificationRepository) {}
  execute(input: NotificationSettingsInput): Promise<NotificationSettings> {
    return this.repository.save(validateNotificationSettings(input))
  }
}

export class SendTestEmail {
  constructor(private readonly repository: NotificationRepository) {}
  /** O teste sempre exige servidor e remetente, mesmo com as notificações desativadas. */
  execute(input: NotificationSettingsInput, to: string): Promise<TestEmailResult> {
    return this.repository.sendTest(validateNotificationSettings(input, true), validateTestRecipient(to))
  }
}
