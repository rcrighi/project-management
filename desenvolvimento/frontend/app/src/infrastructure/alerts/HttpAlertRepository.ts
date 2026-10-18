import type { Alerts } from '@/domain/alerts/Alert'
import type { AlertRepository } from '@/domain/alerts/AlertRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpAlertRepository implements AlertRepository {
  constructor(private readonly http: HttpClient) {}

  list(options: { projectId?: string; dueSoonDays?: number; staleDays?: number } = {}): Promise<Alerts> {
    const query = new URLSearchParams()
    if (options.projectId) query.set('projectId', options.projectId)
    if (options.dueSoonDays !== undefined) query.set('dueSoonDays', String(options.dueSoonDays))
    if (options.staleDays !== undefined) query.set('staleDays', String(options.staleDays))
    const qs = query.toString()
    return this.http.request('GET', `/api/alerts${qs ? `?${qs}` : ''}`)
  }
}
