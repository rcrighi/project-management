import type { NotificationSettings, NotificationSettingsInput, TestEmailResult } from '@/domain/notifications/Notification'
import type { NotificationRepository } from '@/domain/notifications/NotificationRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpNotificationRepository implements NotificationRepository {
  private readonly resource = '/api/settings/notifications'

  constructor(private readonly http: HttpClient) {}

  get(): Promise<NotificationSettings> {
    return this.http.request('GET', this.resource)
  }

  save(input: NotificationSettingsInput): Promise<NotificationSettings> {
    return this.http.request('PUT', this.resource, input)
  }

  sendTest(input: NotificationSettingsInput, to: string): Promise<TestEmailResult> {
    return this.http.request('POST', `${this.resource}/test`, { settings: input, to })
  }
}
