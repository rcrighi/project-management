import type { ColumnDraft } from '@/domain/boards/BoardRules'
import type { ImpactInput, ImpactReason } from '@/domain/impacts/Impact'
import type { MoveDirection, NewTask, Schedule, TaskUpdate } from '@/domain/schedules/Schedule'
import type { ScheduleRepository } from '@/domain/schedules/ScheduleRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpScheduleRepository implements ScheduleRepository {
  constructor(private readonly http: HttpClient) {}

  private base = (projectId: string) => `/api/projects/${projectId}/schedule`

  get(projectId: string): Promise<Schedule> {
    return this.http.request('GET', this.base(projectId))
  }
  addTask(projectId: string, task: NewTask): Promise<Schedule> {
    return this.http.request('POST', `${this.base(projectId)}/tasks`, task)
  }
  updateTask(projectId: string, taskId: string, update: TaskUpdate): Promise<Schedule> {
    return this.http.request('PUT', `${this.base(projectId)}/tasks/${taskId}`, update)
  }
  deleteTask(projectId: string, taskId: string): Promise<Schedule> {
    return this.http.request('DELETE', `${this.base(projectId)}/tasks/${taskId}`)
  }
  duplicateTask(projectId: string, taskId: string, shiftDays: number): Promise<Schedule> {
    return this.http.request('POST', `${this.base(projectId)}/tasks/${taskId}/duplicate`, { shiftDays })
  }
  indent(projectId: string, taskId: string): Promise<Schedule> {
    return this.http.request('POST', `${this.base(projectId)}/tasks/${taskId}/indent`)
  }
  outdent(projectId: string, taskId: string): Promise<Schedule> {
    return this.http.request('POST', `${this.base(projectId)}/tasks/${taskId}/outdent`)
  }
  setColumn(projectId: string, taskId: string, columnId: string): Promise<Schedule> {
    return this.http.request('PUT', `${this.base(projectId)}/tasks/${taskId}/status`, { columnId })
  }
  addImpact(projectId: string, taskId: string, input: ImpactInput): Promise<Schedule> {
    return this.http.request('POST', `${this.base(projectId)}/tasks/${taskId}/impacts`, input)
  }
  updateImpact(projectId: string, impactId: string, input: ImpactInput, resolved: boolean): Promise<Schedule> {
    return this.http.request('PUT', `/api/projects/${projectId}/impacts/${impactId}`, { ...input, resolved })
  }
  deleteImpact(projectId: string, impactId: string): Promise<Schedule> {
    return this.http.request('DELETE', `/api/projects/${projectId}/impacts/${impactId}`)
  }
  listImpactReasons(projectId: string): Promise<ImpactReason[]> {
    return this.http.request('GET', `/api/projects/${projectId}/impact-reasons`)
  }
  addImpactReason(projectId: string, name: string): Promise<ImpactReason[]> {
    return this.http.request('POST', `/api/projects/${projectId}/impact-reasons`, { name })
  }
  updateImpactReason(projectId: string, reasonId: string, name: string): Promise<ImpactReason[]> {
    return this.http.request('PUT', `/api/projects/${projectId}/impact-reasons/${reasonId}`, { name })
  }
  deleteImpactReason(projectId: string, reasonId: string): Promise<ImpactReason[]> {
    return this.http.request('DELETE', `/api/projects/${projectId}/impact-reasons/${reasonId}`)
  }
  configureBoard(projectId: string, columns: ColumnDraft[], reassign: Record<string, string>): Promise<Schedule> {
    return this.http.request('PUT', `/api/projects/${projectId}/board/columns`, { columns, reassign })
  }
  saveBaseline(projectId: string): Promise<Schedule> {
    return this.http.request('POST', `${this.base(projectId)}/baseline`)
  }
  clearBaseline(projectId: string): Promise<Schedule> {
    return this.http.request('DELETE', `${this.base(projectId)}/baseline`)
  }
  move(projectId: string, taskId: string, direction: MoveDirection): Promise<Schedule> {
    return this.http.request('POST', `${this.base(projectId)}/tasks/${taskId}/move`, { direction })
  }
}
