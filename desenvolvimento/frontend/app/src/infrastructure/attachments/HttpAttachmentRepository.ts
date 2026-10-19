import type { AttachmentInput, AttachmentUpdate, TaskAttachment } from '@/domain/attachments/Attachment'
import type { AttachmentRepository } from '@/domain/attachments/AttachmentRepository'
import type { FileTransferClient, HttpClient } from '../http/HttpClient'

export class HttpAttachmentRepository implements AttachmentRepository {
  constructor(private readonly http: HttpClient & FileTransferClient) {}

  private base = (projectId: string) => `/api/projects/${projectId}`

  list(projectId: string, taskId: string): Promise<TaskAttachment[]> {
    return this.http.request('GET', `${this.base(projectId)}/schedule/tasks/${taskId}/attachments`)
  }
  add(projectId: string, taskId: string, input: AttachmentInput): Promise<TaskAttachment[]> {
    const form = new FormData()
    form.append('kind', input.kind)
    form.append('description', input.description)
    form.append('file', input.file, input.file.name)
    return this.http.upload(`${this.base(projectId)}/schedule/tasks/${taskId}/attachments`, form)
  }
  update(projectId: string, attachmentId: string, input: AttachmentUpdate): Promise<TaskAttachment[]> {
    return this.http.request('PUT', `${this.base(projectId)}/attachments/${attachmentId}`, input)
  }
  remove(projectId: string, attachmentId: string): Promise<TaskAttachment[]> {
    return this.http.request('DELETE', `${this.base(projectId)}/attachments/${attachmentId}`)
  }
  download(projectId: string, attachmentId: string): Promise<Blob> {
    return this.http.download(`${this.base(projectId)}/attachments/${attachmentId}/content`)
  }
}
