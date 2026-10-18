import type { Alerts } from '@/domain/alerts/Alert'
import type { AlertRepository } from '@/domain/alerts/AlertRepository'

export class ListDeadlineAlerts {
  constructor(private readonly repository: AlertRepository) {}
  execute(options?: { projectId?: string; dueSoonDays?: number; staleDays?: number }): Promise<Alerts> {
    return this.repository.list(options)
  }
}
