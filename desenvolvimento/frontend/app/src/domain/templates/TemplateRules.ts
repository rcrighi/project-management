import { DomainError } from '../shared/DomainError'
import type { ProjectTemplate, SaveTemplateInput } from './Template'
import { L, LF, LP } from '../shared/Localization'

export const TEMPLATE_NAME_MAX = 150
export const TEMPLATE_DESCRIPTION_MAX = 500

export function validateSaveTemplate(input: SaveTemplateInput): SaveTemplateInput {
  const name = input.name.trim()
  const description = input.description.trim()
  if (!name) throw new DomainError(L('O nome do modelo é obrigatório.'))
  if (name.length > TEMPLATE_NAME_MAX) throw new DomainError(LF('O nome do modelo deve ter no máximo {TEMPLATE_NAME_MAX} caracteres.', { TEMPLATE_NAME_MAX }))
  if (description.length > TEMPLATE_DESCRIPTION_MAX) throw new DomainError(LF('A descrição deve ter no máximo {TEMPLATE_DESCRIPTION_MAX} caracteres.', { TEMPLATE_DESCRIPTION_MAX }))
  if (!input.includeSchedule && !input.includeBoard && !input.includeExpenses)
    throw new DomainError(L('Escolha ao menos um item para salvar no modelo: cronograma, quadro ou despesas.'))
  return { ...input, name, description }
}

/** Resumo do que o modelo contém, ex.: "12 tarefas · 4 colunas". Vazio quando o modelo só tem o cadastro. */
export function templateContents(t: ProjectTemplate): { key: 'schedule' | 'board' | 'expenses'; label: string }[] {
  const plural = LP
  const items: { key: 'schedule' | 'board' | 'expenses'; label: string }[] = []
  if (t.taskCount) items.push({ key: 'schedule', label: plural(t.taskCount, 'tarefa', 'tarefas') })
  if (t.columnCount) items.push({ key: 'board', label: plural(t.columnCount, 'coluna', 'colunas') })
  if (t.expenseCount) items.push({ key: 'expenses', label: plural(t.expenseCount, 'despesa', 'despesas') })
  return items
}

export const filterTemplates = (list: ProjectTemplate[], search: string): ProjectTemplate[] => {
  const q = search.trim().toLowerCase()
  return q ? list.filter((t) => `${t.name} ${t.description}`.toLowerCase().includes(q)) : list
}
