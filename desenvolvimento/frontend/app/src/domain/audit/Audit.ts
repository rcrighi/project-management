import { COMMENT_KIND_LABELS, type CommentKind } from '../comments/Comment'
import { IMPACT_CATEGORY_LABELS, IMPACT_SEVERITY_LABELS, type ImpactCategory, type ImpactSeverity } from '../impacts/Impact'
import { formatBR } from '../schedules/dates'
import { L, localized } from '../shared/Localization'

export type AuditAction =
  | 'Created' | 'Updated' | 'StatusChanged' | 'Moved' | 'Indented' | 'Outdented' | 'Deleted' | 'Recalculated'
  | 'CommentAdded' | 'CommentEdited' | 'CommentRemoved'
  | 'ImpactAdded' | 'ImpactEdited' | 'ImpactResolved' | 'ImpactReopened' | 'ImpactRemoved'

/** Eventos que só têm o valor novo (criação) ou só o antigo (remoção). */
export const ADDED_ACTIONS: AuditAction[] = ['Created', 'CommentAdded', 'ImpactAdded']
export const REMOVED_ACTIONS: AuditAction[] = ['Deleted', 'CommentRemoved', 'ImpactRemoved']

export interface FieldChange {
  field: string
  from: string | null
  to: string | null
}

export interface AuditEntry {
  id: string
  taskId: string
  taskName: string
  action: AuditAction
  changedBy: string
  at: string
  changes: FieldChange[]
}

export const AUDIT_ACTION_LABELS: Record<AuditAction, string> = localized({
  Created: 'Criada', Updated: 'Editada', StatusChanged: 'Estado alterado', Moved: 'Reordenada', Indented: 'Recuada',
  Outdented: 'Avançada de nível', Deleted: 'Excluída', Recalculated: 'Recalculada automaticamente',
  CommentAdded: 'Registro no diário', CommentEdited: 'Diário editado', CommentRemoved: 'Diário excluído',
  ImpactAdded: 'Impacto registrado', ImpactEdited: 'Impacto editado', ImpactResolved: 'Impacto resolvido', ImpactReopened: 'Impacto reaberto', ImpactRemoved: 'Impacto excluído',
})

export const AUDIT_ACTION_COLORS: Record<AuditAction, string> = {
  Created: '#2e7d5c', Updated: '#6e3f75', StatusChanged: '#3f5fae', Moved: '#6f6962', Indented: '#6f6962',
  Outdented: '#6f6962', Deleted: '#c9302c', Recalculated: '#c9810f',
  CommentAdded: '#3f5fae', CommentEdited: '#3f5fae', CommentRemoved: '#c9302c',
  ImpactAdded: '#e05a2b', ImpactEdited: '#e05a2b', ImpactResolved: '#2e9e6b', ImpactReopened: '#c9810f', ImpactRemoved: '#c9302c',
}

export const FIELD_LABELS: Record<string, string> = localized({
  name: 'Título', status: 'Estado', percentComplete: '% concluído', durationDays: 'Duração (dias úteis)', start: 'Início',
  finish: 'Término', resourceNames: 'Responsável', notes: 'Descrição', predecessors: 'Predecessoras', level: 'Nível', position: 'Posição',
  'comment.kind': 'Tipo do registro', 'comment.content': 'Comentário', 'comment.occurredOn': 'Data do fato',
  'impact.category': 'Categoria', 'impact.reason': 'Motivo', 'impact.severity': 'Severidade', 'impact.description': 'Descrição do impacto',
  'impact.delayDays': 'Dias de atraso', 'impact.resolved': 'Situação',
})

const DATE_FIELDS = new Set(['start', 'finish', 'comment.occurredOn'])

/** Formata o valor de um campo para exibição ("—" quando vazio). */
export function formatAuditValue(field: string, value: string | null): string {
  if (value === null || value === '') return '—'
  if (DATE_FIELDS.has(field)) return formatBR(value)
  if (field === 'percentComplete') return `${value}%`
  if (field === 'comment.kind') return COMMENT_KIND_LABELS[value as CommentKind] ?? value
  if (field === 'impact.category') return IMPACT_CATEGORY_LABELS[value as ImpactCategory] ?? value
  if (field === 'impact.severity') return IMPACT_SEVERITY_LABELS[value as ImpactSeverity] ?? value
  if (field === 'impact.resolved') return value === 'true' ? 'Resolvido' : L('Em aberto')
  return value
}

const csvCell = (v: string) => (/[";\n\r]/.test(v) ? `"${v.replace(/"/g, '""')}"` : v)

/** CSV (separador ";") com uma linha por campo alterado, para anexar a auditorias. */
export function auditToCsv(entries: AuditEntry[]): string {
  const rows = [['Data/hora', 'Usuário', L('Ação'), 'Campo', 'De', 'Para']]
  for (const e of entries) {
    const when = new Date(e.at).toLocaleString('pt-BR')
    if (!e.changes.length) rows.push([when, e.changedBy, AUDIT_ACTION_LABELS[e.action], '', '', ''])
    for (const c of e.changes) {
      rows.push([when, e.changedBy, AUDIT_ACTION_LABELS[e.action], FIELD_LABELS[c.field] ?? c.field, formatAuditValue(c.field, c.from), formatAuditValue(c.field, c.to)])
    }
  }
  return rows.map((r) => r.map(csvCell).join(';')).join('\r\n')
}
