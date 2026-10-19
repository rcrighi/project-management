import { DomainError } from '../shared/DomainError'
import { LF, localized } from '../shared/Localization'

export type CommentKind = 'Daily' | 'Checkpoint' | 'Decision' | 'Risk' | 'Learning' | 'Note'

export const COMMENT_KINDS: CommentKind[] = ['Daily', 'Checkpoint', 'Decision', 'Risk', 'Learning', 'Note']

export const COMMENT_KIND_LABELS: Record<CommentKind, string> = localized({
  Daily: 'Daily', Checkpoint: 'Checkpoint', Decision: 'Decisão', Risk: 'Risco', Learning: 'Aprendizado', Note: 'Nota',
})

export const COMMENT_KIND_COLORS: Record<CommentKind, string> = {
  Daily: '#3f5fae', Checkpoint: '#6e3f75', Decision: '#2e7d5c', Risk: '#c9302c', Learning: '#c9810f', Note: '#6f6962',
}

export const MAX_COMMENT_LENGTH = 4000

/** Entrada do diário do projeto, registrada numa tarefa. */
export interface TaskComment {
  id: string
  taskId: string
  kind: CommentKind
  content: string
  /** Dia em que o fato aconteceu (AAAA-MM-DD). */
  occurredOn: string
  createdAt: string
  editedAt: string | null
  createdBy: string
}

export interface CommentInput {
  kind: CommentKind
  content: string
  occurredOn: string | null
}

export function validateComment(input: CommentInput): CommentInput {
  const content = (input.content ?? '').trim()
  if (!content) throw new DomainError('Escreva o comentário.')
  if (content.length > MAX_COMMENT_LENGTH) throw new DomainError(LF('O comentário deve ter no máximo {MAX_COMMENT_LENGTH} caracteres.', { MAX_COMMENT_LENGTH }))
  return { ...input, content }
}

/** Agrupa por dia do acontecimento, dias mais recentes primeiro (a ordem interna do dia é preservada). */
export function groupByDay(comments: TaskComment[]): { date: string; items: TaskComment[] }[] {
  const groups = new Map<string, TaskComment[]>()
  for (const c of comments) groups.set(c.occurredOn, [...(groups.get(c.occurredOn) ?? []), c])
  return [...groups].sort((a, b) => b[0].localeCompare(a[0])).map(([date, items]) => ({ date, items }))
}
