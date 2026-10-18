import type { Alerts } from './Alert'

export interface AlertRepository {
  /** Alertas de todos os projetos ou, com `projectId`, de um só. Os limites são opcionais (o servidor tem padrão). */
  list(options?: { projectId?: string; dueSoonDays?: number; staleDays?: number }): Promise<Alerts>
}
