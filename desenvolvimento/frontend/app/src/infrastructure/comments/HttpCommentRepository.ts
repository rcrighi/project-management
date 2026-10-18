import type { CommentInput, TaskComment } from '@/domain/comments/Comment'
import type { CommentRepository } from '@/domain/comments/CommentRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpCommentRepository implements CommentRepository {
  constructor(private readonly http: HttpClient) {}

  private base = (projectId: string) => `/api/projects/${projectId}`

  list(projectId: string, taskId: string): Promise<TaskComment[]> {
    return this.http.request('GET', `${this.base(projectId)}/schedule/tasks/${taskId}/comments`)
  }
  add(projectId: string, taskId: string, input: CommentInput): Promise<TaskComment[]> {
    return this.http.request('POST', `${this.base(projectId)}/schedule/tasks/${taskId}/comments`, input)
  }
  update(projectId: string, commentId: string, input: CommentInput): Promise<TaskComment[]> {
    return this.http.request('PUT', `${this.base(projectId)}/comments/${commentId}`, input)
  }
  remove(projectId: string, commentId: string): Promise<TaskComment[]> {
    return this.http.request('DELETE', `${this.base(projectId)}/comments/${commentId}`)
  }
}
