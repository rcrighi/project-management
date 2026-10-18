import { validateComment, type CommentInput, type TaskComment } from '@/domain/comments/Comment'
import type { CommentRepository } from '@/domain/comments/CommentRepository'

export class ListTaskComments {
  constructor(private readonly repository: CommentRepository) {}
  execute(projectId: string, taskId: string): Promise<TaskComment[]> {
    return this.repository.list(projectId, taskId)
  }
}

export class AddTaskComment {
  constructor(private readonly repository: CommentRepository) {}
  execute(projectId: string, taskId: string, input: CommentInput): Promise<TaskComment[]> {
    return this.repository.add(projectId, taskId, validateComment(input))
  }
}

export class UpdateTaskComment {
  constructor(private readonly repository: CommentRepository) {}
  execute(projectId: string, commentId: string, input: CommentInput): Promise<TaskComment[]> {
    return this.repository.update(projectId, commentId, validateComment(input))
  }
}

export class DeleteTaskComment {
  constructor(private readonly repository: CommentRepository) {}
  execute(projectId: string, commentId: string): Promise<TaskComment[]> {
    return this.repository.remove(projectId, commentId)
  }
}
