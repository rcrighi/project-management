import { DomainError } from '../shared/DomainError'
import type { BoardColumnDef, BoardStatus } from '../schedules/Schedule'
import { L, LF, localized } from '../shared/Localization'

export const MAX_COLUMNS = 12
export const MAX_COLUMN_NAME = 30

/** Coluna enviada ao salvar: sem `id` = coluna nova. */
export interface ColumnDraft {
  id: string | null
  name: string
  color: string
  category: BoardStatus
  wipLimit: number | null
}

export const CATEGORY_LABELS: Record<BoardStatus, string> = localized({
  New: 'Proposto',
  Active: 'Em andamento',
  Resolved: 'Resolvido',
  Closed: 'Concluído',
})

/** O que cada estado faz com o % concluído da tarefa (mostrado como ajuda na configuração). */
export const CATEGORY_HINTS: Record<BoardStatus, string> = localized({
  New: 'Ainda não iniciado: ao entrar aqui, o % concluído volta a 0.',
  Active: 'Em execução: mantém o % concluído atual.',
  Resolved: 'Pronto para validação: o % concluído sobe para pelo menos 90.',
  Closed: 'Finalizado: o % concluído vai a 100.',
})

export const COLUMN_COLORS = ['#b2b2b2', '#007acc', '#ff9d00', '#339933', '#8a2be2', '#d13438', '#00a3a3', '#c65d3b']

const REQUIRED: BoardStatus[] = ['New', 'Active', 'Closed']

export const toDraft = (c: BoardColumnDef): ColumnDraft => ({ id: c.id, name: c.name, color: c.color, category: c.category, wipLimit: c.wipLimit })

/** Mesmas regras do servidor, para avisar o usuário antes de enviar. */
export function validateColumns(columns: ColumnDraft[]): ColumnDraft[] {
  if (columns.length > MAX_COLUMNS) throw new DomainError(LF('O board pode ter no máximo {MAX_COLUMNS} colunas.', { MAX_COLUMNS }))

  const names = new Set<string>()
  const cleaned = columns.map((c) => {
    const name = (c.name ?? '').trim()
    if (!name) throw new DomainError(L('O nome da coluna é obrigatório.'))
    if (name.length > MAX_COLUMN_NAME) throw new DomainError(LF('O nome da coluna deve ter no máximo {MAX_COLUMN_NAME} caracteres.', { MAX_COLUMN_NAME }))
    if (names.has(name.toLowerCase())) throw new DomainError(LF('Já existe uma coluna chamada "{name}".', { name }))
    names.add(name.toLowerCase())
    if (!/^#[0-9a-fA-F]{6}$/.test(c.color)) throw new DomainError(L('Cor inválida. Use o formato #RRGGBB.'))
    if (c.wipLimit !== null && (!Number.isInteger(c.wipLimit) || c.wipLimit < 1 || c.wipLimit > 99)) {
      throw new DomainError(LF('O limite de itens de "{name}" deve estar entre 1 e 99.', { name }))
    }
    return { ...c, name }
  })

  for (const required of REQUIRED) {
    if (!cleaned.some((c) => c.category === required)) {
      throw new DomainError(LF('É preciso ter ao menos uma coluna no estado "{n}".', { n: CATEGORY_LABELS[required] }))
    }
  }
  return cleaned
}
