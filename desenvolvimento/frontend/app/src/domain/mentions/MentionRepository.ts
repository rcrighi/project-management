import type { MentionableUser, UserNotifications } from './Mention'

export interface MentionRepository {
  listMentionable(projectId: string): Promise<MentionableUser[]>
  listMine(): Promise<UserNotifications>
  markRead(id: string): Promise<UserNotifications>
  markAllRead(): Promise<UserNotifications>
}
