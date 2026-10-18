/** Retrato diário do andamento do projeto, gravado pelo servidor. */
export interface ProgressPoint {
  date: string
  percentComplete: number
  totalTasks: number
  doneTasks: number
}
