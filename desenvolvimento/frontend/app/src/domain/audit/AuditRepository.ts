import type { AuditEntry } from './Audit'

export interface AuditRepository {
  history(projectId: string, taskId: string): Promise<AuditEntry[]>
  /** Alterações do projeto inteiro, da mais recente para a mais antiga. */
  projectHistory(projectId: string): Promise<AuditEntry[]>
}
