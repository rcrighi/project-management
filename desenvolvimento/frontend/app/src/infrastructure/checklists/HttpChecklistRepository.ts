import type { ChecklistInput, ChecklistItem } from '@/domain/checklists/Checklist'
import type { ChecklistRepository } from '@/domain/checklists/ChecklistRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpChecklistRepository implements ChecklistRepository {
  constructor(private readonly http: HttpClient) {}

  private base = (projectId: string) => `/api/projects/${projectId}`

  list(projectId: string, taskId: string): Promise<ChecklistItem[]> {
    return this.http.request('GET', `${this.base(projectId)}/schedule/tasks/${taskId}/checklist`)
  }
  add(projectId: string, taskId: string, input: ChecklistInput): Promise<ChecklistItem[]> {
    return this.http.request('POST', `${this.base(projectId)}/schedule/tasks/${taskId}/checklist`, input)
  }
  update(projectId: string, itemId: string, input: ChecklistInput): Promise<ChecklistItem[]> {
    return this.http.request('PUT', `${this.base(projectId)}/checklist/${itemId}`, input)
  }
  remove(projectId: string, itemId: string): Promise<ChecklistItem[]> {
    return this.http.request('DELETE', `${this.base(projectId)}/checklist/${itemId}`)
  }
}
