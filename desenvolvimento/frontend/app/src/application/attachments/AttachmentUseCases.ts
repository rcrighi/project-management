import { validateAttachment, validateDescription, type AttachmentInput, type AttachmentUpdate, type TaskAttachment } from '@/domain/attachments/Attachment'
import type { AttachmentRepository } from '@/domain/attachments/AttachmentRepository'

export class ListTaskAttachments {
  constructor(private readonly repository: AttachmentRepository) {}
  execute(projectId: string, taskId: string): Promise<TaskAttachment[]> {
    return this.repository.list(projectId, taskId)
  }
}

export class AddTaskAttachment {
  constructor(private readonly repository: AttachmentRepository) {}
  execute(projectId: string, taskId: string, input: AttachmentInput): Promise<TaskAttachment[]> {
    return this.repository.add(projectId, taskId, validateAttachment(input))
  }
}

export class UpdateTaskAttachment {
  constructor(private readonly repository: AttachmentRepository) {}
  execute(projectId: string, attachmentId: string, input: AttachmentUpdate): Promise<TaskAttachment[]> {
    return this.repository.update(projectId, attachmentId, { ...input, description: validateDescription(input.description) })
  }
}

export class DeleteTaskAttachment {
  constructor(private readonly repository: AttachmentRepository) {}
  execute(projectId: string, attachmentId: string): Promise<TaskAttachment[]> {
    return this.repository.remove(projectId, attachmentId)
  }
}

export class DownloadTaskAttachment {
  constructor(private readonly repository: AttachmentRepository) {}
  execute(projectId: string, attachmentId: string): Promise<Blob> {
    return this.repository.download(projectId, attachmentId)
  }
}
