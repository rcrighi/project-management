import type { AttachmentInput, AttachmentUpdate, TaskAttachment } from './Attachment'

/** Adicionar, alterar e remover devolvem a lista atualizada de anexos da tarefa. */
export interface AttachmentRepository {
  list(projectId: string, taskId: string): Promise<TaskAttachment[]>
  add(projectId: string, taskId: string, input: AttachmentInput): Promise<TaskAttachment[]>
  update(projectId: string, attachmentId: string, input: AttachmentUpdate): Promise<TaskAttachment[]>
  remove(projectId: string, attachmentId: string): Promise<TaskAttachment[]>
  download(projectId: string, attachmentId: string): Promise<Blob>
}
