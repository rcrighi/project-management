import type { ProjectInput, ProjectType } from '../projects/Project'

/** Modelo de projeto salvo para reaproveitar cronograma, quadro e despesas. */
export interface ProjectTemplate {
  id: string
  name: string
  description: string
  type: ProjectType
  version: string
  plannedValue: number
  returnValue: number
  sourceProjectName: string
  createdBy: string
  createdAt: string
  taskCount: number
  columnCount: number
  resourceCount: number
  expenseCount: number
}

/** O que do projeto vai para o modelo. */
export interface SaveTemplateInput {
  name: string
  description: string
  includeSchedule: boolean
  includeBoard: boolean
  includeExpenses: boolean
}

export interface CreateFromTemplateInput {
  project: ProjectInput
  /** Início da primeira tarefa (AAAA-MM-DD); as demais datas e as dos custos acompanham. */
  startDate: string
}
