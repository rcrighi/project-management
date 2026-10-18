import type { MentionableUser, UserNotifications } from '@/domain/mentions/Mention'
import type { MentionRepository } from '@/domain/mentions/MentionRepository'

export class ListMentionableUsers {
  constructor(private readonly repository: MentionRepository) {}
  execute(projectId: string): Promise<MentionableUser[]> {
    return this.repository.listMentionable(projectId)
  }
}

export class ListMyNotifications {
  constructor(private readonly repository: MentionRepository) {}
  execute(): Promise<UserNotifications> {
    return this.repository.listMine()
  }
}

export class MarkNotificationRead {
  constructor(private readonly repository: MentionRepository) {}
  execute(id: string): Promise<UserNotifications> {
    return this.repository.markRead(id)
  }
}

export class MarkAllNotificationsRead {
  constructor(private readonly repository: MentionRepository) {}
  execute(): Promise<UserNotifications> {
    return this.repository.markAllRead()
  }
}
