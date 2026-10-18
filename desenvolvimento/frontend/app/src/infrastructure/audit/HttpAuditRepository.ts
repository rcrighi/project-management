import type { AuditEntry } from '@/domain/audit/Audit'
import type { AuditRepository } from '@/domain/audit/AuditRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpAuditRepository implements AuditRepository {
  constructor(private readonly http: HttpClient) {}

  history(projectId: string, taskId: string): Promise<AuditEntry[]> {
    return this.http.request('GET', `/api/projects/${projectId}/schedule/tasks/${taskId}/history`)
  }

  projectHistory(projectId: string): Promise<AuditEntry[]> {
    return this.http.request('GET', `/api/projects/${projectId}/history?take=1000`)
  }
}
