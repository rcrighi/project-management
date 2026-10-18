import type { CommentInput, TaskComment } from './Comment'

/** Toda operação devolve a lista atualizada de comentários da tarefa. */
export interface CommentRepository {
  list(projectId: string, taskId: string): Promise<TaskComment[]>
  add(projectId: string, taskId: string, input: CommentInput): Promise<TaskComment[]>
  update(projectId: string, commentId: string, input: CommentInput): Promise<TaskComment[]>
  remove(projectId: string, commentId: string): Promise<TaskComment[]>
}
