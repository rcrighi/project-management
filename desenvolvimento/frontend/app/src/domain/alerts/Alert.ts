import { L, LF, LP } from '../shared/Localization'
/**
 * Atrasada: já passou do término. A vencer: termina hoje ou dentro da janela de aviso. Parado: projeto sem atividade há N dias.
 * Sem acompanhamento: atividade em execução sem atualização (andamento, anotação ou impedimento) há N dias úteis.
 */
export type AlertKind = 'TaskOverdue' | 'TaskDueSoon' | 'ProjectStale' | 'TaskNoUpdate'

export interface DeadlineAlert {
  kind: AlertKind
  projectId: string
  projectName: string
  taskId: string | null
  taskName: string | null
  /** Término da tarefa (AAAA-MM-DD); nulo para projeto parado. */
  finish: string | null
  /** Atrasada: dias de atraso. A vencer: dias restantes (0 = hoje). Parado: dias sem atividade. Sem acompanhamento: dias úteis sem atualização. */
  days: number
}

export interface Alerts {
  items: DeadlineAlert[]
  overdue: number
  dueSoon: number
  stale: number
  /** Atividades em execução sem atualização de acompanhamento (só nos projetos que ligaram essa regra). */
  noUpdate?: number
  dueSoonDays: number
  staleDays: number
}

const plural = LP

/** Título do alerta: a tarefa ou, para projeto parado, o próprio projeto. */
export function alertTitle(a: DeadlineAlert): string {
  return a.kind === 'ProjectStale' ? a.projectName : (a.taskName ?? a.projectName)
}

/** Frase curta com o motivo do alerta ("Atrasada há 2 dias", "Vence hoje", "Sem atualização há 7 dias"). */
export function alertReason(a: DeadlineAlert): string {
  switch (a.kind) {
    case 'TaskOverdue': return LF('Atrasada há {n}', { n: plural(a.days, 'dia', 'dias') })
    case 'TaskDueSoon': return a.days === 0 ? L('Vence hoje') : a.days === 1 ? L('Vence amanhã') : LF('Vence em {days} dias', { days: a.days })
    case 'ProjectStale': return LF('Sem atualização há {n}', { n: plural(a.days, 'dia', 'dias') })
    case 'TaskNoUpdate': return LF('Sem acompanhamento há {n}', { n: plural(a.days, 'dia útil', 'dias úteis') })
  }
}

/** Destino ao clicar: a tarefa no cronograma ou, para projeto parado, o cronograma do projeto. */
export function alertRoute(a: DeadlineAlert): { path: string; query?: { task: string } } {
  const path = `/projetos/${a.projectId}/cronograma`
  return a.taskId ? { path, query: { task: a.taskId } } : { path }
}

/** Alertas que pedem ação imediata (atrasadas e projetos parados) — usado para destacar o contador. */
export const hasUrgent = (alerts: Alerts): boolean => alerts.overdue > 0 || alerts.stale > 0
