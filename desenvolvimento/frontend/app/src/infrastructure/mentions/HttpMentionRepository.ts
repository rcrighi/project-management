import type { MentionableUser, UserNotifications } from '@/domain/mentions/Mention'
import type { MentionRepository } from '@/domain/mentions/MentionRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpMentionRepository implements MentionRepository {
  constructor(private readonly http: HttpClient) {}

  listMentionable(projectId: string): Promise<MentionableUser[]> {
    return this.http.request('GET', `/api/projects/${projectId}/mentionable`)
  }
  listMine(): Promise<UserNotifications> {
    return this.http.request('GET', '/api/me/notifications')
  }
  markRead(id: string): Promise<UserNotifications> {
    return this.http.request('POST', `/api/me/notifications/${id}/read`)
  }
  markAllRead(): Promise<UserNotifications> {
    return this.http.request('POST', '/api/me/notifications/read-all')
  }
}
