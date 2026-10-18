import type { TaskImpact } from '../impacts/Impact'

export type DependencyType = 'FS' | 'SS' | 'FF' | 'SF'
export type MoveDirection = 'Up' | 'Down'
/** Estado da tarefa no Board (Kanban), como no Azure DevOps. */
export type BoardStatus = 'New' | 'Active' | 'Resolved' | 'Closed'

/** Coluna do board; `category` é o estado do cronograma que ela representa (define o % concluído). */
export interface BoardColumnDef {
  id: string
  name: string
  color: string
  category: BoardStatus
  wipLimit: number | null
  position: number
}

export interface Dependency {
  taskId: string
  rowNumber: number
  type: DependencyType
  lagDays: number
}

/** Vínculo enviado ao salvar (a API identifica as predecessoras pelo id). */
export interface DependencyInput {
  taskId: string
  type: DependencyType
  lagDays: number
}

export interface ScheduleTask {
  id: string
  rowNumber: number
  wbs: string
  level: number
  name: string
  durationDays: number
  /** Datas no formato AAAA-MM-DD. */
  start: string
  finish: string
  percentComplete: number
  resourceNames: string
  notes: string
  isSummary: boolean
  isMilestone: boolean
  status: BoardStatus
  /** Coluna do board em que o card aparece (nula para tarefas-resumo). */
  columnId: string | null
  predecessors: Dependency[]
  /** Impactos registrados na atividade (abertos primeiro). */
  impacts: TaskImpact[]
  /** Datas da baseline (nulas se a tarefa não está em nenhuma baseline). */
  baselineStart: string | null
  baselineFinish: string | null
  /** Folga total em dias úteis; a tarefa é crítica quando não há folga (atrasá-la atrasa o projeto). */
  slackDays: number
  isCritical: boolean
}

export interface Schedule {
  projectId: string
  projectName: string
  start: string | null
  finish: string | null
  percentComplete: number
  tasks: ScheduleTask[]
  columns: BoardColumnDef[]
  hasBaseline: boolean
}

export interface TaskUpdate {
  name: string
  durationDays: number
  start: string
  percentComplete: number
  resourceNames: string
  notes: string
  predecessors: DependencyInput[]
}

export interface NewTask {
  name?: string
  afterTaskId?: string | null
  durationDays: number
}

export const MAX_DURATION_DAYS = 3650
