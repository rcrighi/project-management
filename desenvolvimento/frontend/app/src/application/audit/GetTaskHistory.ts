import type { AuditEntry } from '@/domain/audit/Audit'
import type { AuditRepository } from '@/domain/audit/AuditRepository'

export class GetTaskHistory {
  constructor(private readonly repository: AuditRepository) {}
  execute(projectId: string, taskId: string): Promise<AuditEntry[]> {
    return this.repository.history(projectId, taskId)
  }
}
