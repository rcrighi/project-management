import type { ColumnDraft } from '../boards/BoardRules'
import type { ImpactInput, ImpactReason } from '../impacts/Impact'
import type { MoveDirection, NewTask, Schedule, TaskUpdate } from './Schedule'

/** Toda operação devolve o cronograma completo e recalculado (as datas de outras tarefas podem mudar). */
export interface ScheduleRepository {
  get(projectId: string): Promise<Schedule>
  addTask(projectId: string, task: NewTask): Promise<Schedule>
  updateTask(projectId: string, taskId: string, update: TaskUpdate): Promise<Schedule>
  deleteTask(projectId: string, taskId: string): Promise<Schedule>
  /** Duplica a tarefa e suas subtarefas logo após o bloco original, deslocando as datas em `shiftDays` dias corridos. */
  duplicateTask(projectId: string, taskId: string, shiftDays: number): Promise<Schedule>
  indent(projectId: string, taskId: string): Promise<Schedule>
  outdent(projectId: string, taskId: string): Promise<Schedule>
  /** Move o card para uma coluna do board. */
  setColumn(projectId: string, taskId: string, columnId: string): Promise<Schedule>
  addImpact(projectId: string, taskId: string, input: ImpactInput): Promise<Schedule>
  updateImpact(projectId: string, impactId: string, input: ImpactInput, resolved: boolean): Promise<Schedule>
  deleteImpact(projectId: string, impactId: string): Promise<Schedule>
  listImpactReasons(projectId: string): Promise<ImpactReason[]>
  addImpactReason(projectId: string, name: string): Promise<ImpactReason[]>
  updateImpactReason(projectId: string, reasonId: string, name: string): Promise<ImpactReason[]>
  deleteImpactReason(projectId: string, reasonId: string): Promise<ImpactReason[]>
  configureBoard(projectId: string, columns: ColumnDraft[], reassign: Record<string, string>): Promise<Schedule>
  /** Congela as datas atuais como baseline (substitui a anterior). */
  saveBaseline(projectId: string): Promise<Schedule>
  clearBaseline(projectId: string): Promise<Schedule>
  move(projectId: string, taskId: string, direction: MoveDirection): Promise<Schedule>
}
