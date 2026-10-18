import type { ProgressPoint } from '@/domain/insights/ProgressPoint'
import type { ProgressRepository } from '@/domain/insights/ProgressRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpProgressRepository implements ProgressRepository {
  constructor(private readonly http: HttpClient) {}

  history(projectId: string): Promise<ProgressPoint[]> {
    return this.http.request('GET', `/api/projects/${projectId}/dashboard/history`)
  }
}
