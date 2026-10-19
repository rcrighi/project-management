import { DomainError } from '../shared/DomainError'
import { L, LF, localized } from '../shared/Localization'

export type AttachmentKind = 'Document' | 'Specification' | 'Evidence' | 'Contract' | 'Minutes' | 'Report' | 'Image' | 'Other'

export const ATTACHMENT_KINDS: AttachmentKind[] = ['Document', 'Specification', 'Evidence', 'Contract', 'Minutes', 'Report', 'Image', 'Other']

export const ATTACHMENT_KIND_LABELS: Record<AttachmentKind, string> = localized({
  Document: 'Documento', Specification: 'Especificação', Evidence: 'Evidência', Contract: 'Contrato', Minutes: 'Ata', Report: 'Relatório', Image: 'Imagem', Other: 'Outro',
})

export const ATTACHMENT_KIND_COLORS: Record<AttachmentKind, string> = {
  Document: '#3f5fae', Specification: '#6e3f75', Evidence: '#2e7d5c', Contract: '#c9810f', Minutes: '#00828a', Report: '#c65d3b', Image: '#8a2be2', Other: '#6f6962',
}

export const MAX_ATTACHMENT_BYTES = 150 * 1024 * 1024
export const MAX_ATTACHMENT_DESCRIPTION = 500

/** Arquivo anexado a uma tarefa (sem o conteúdo, que só é baixado sob demanda). */
export interface TaskAttachment {
  id: string
  taskId: string
  kind: AttachmentKind
  fileName: string
  contentType: string
  sizeBytes: number
  description: string
  createdAt: string
  createdBy: string
}

export interface AttachmentInput {
  kind: AttachmentKind
  file: File
  description: string
}

export interface AttachmentUpdate {
  kind: AttachmentKind
  description: string
}

export function formatSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(bytes < 10 * 1024 ? 1 : 0)} KB`
  return `${(bytes / 1024 / 1024).toFixed(1)} MB`
}

/** Sugere a classificação a partir do nome e do tipo do arquivo escolhido. */
export function suggestKind(fileName: string, contentType: string): AttachmentKind {
  const name = fileName.toLowerCase()
  if (contentType.startsWith('image/')) return 'Image'
  if (/contrato|contract/.test(name)) return 'Contract'
  if (/\bata\b|ata[-_ ]|minuta|minutes/.test(name)) return 'Minutes'
  if (/relat[oó]rio|report/.test(name)) return 'Report'
  if (/especifica|spec|requisito/.test(name)) return 'Specification'
  if (/evid[eê]ncia|print|screenshot/.test(name)) return 'Evidence'
  return 'Document'
}

export function validateFile(file: { name: string; size: number }): void {
  if (!file.name.trim()) throw new DomainError(L('Informe o nome do arquivo.'))
  if (file.size === 0) throw new DomainError(L('O arquivo está vazio.'))
  if (file.size > MAX_ATTACHMENT_BYTES) throw new DomainError(LF('O arquivo deve ter no máximo {n} MB (o escolhido tem {n2}).', { n: MAX_ATTACHMENT_BYTES / 1024 / 1024, n2: formatSize(file.size) }))
}

export function validateDescription(description: string): string {
  const text = (description ?? '').trim()
  if (text.length > MAX_ATTACHMENT_DESCRIPTION) throw new DomainError(LF('A descrição deve ter no máximo {MAX_ATTACHMENT_DESCRIPTION} caracteres.', { MAX_ATTACHMENT_DESCRIPTION }))
  return text
}

export function validateAttachment(input: AttachmentInput): AttachmentInput {
  if (!input.file) throw new DomainError(L('Escolha um arquivo para anexar.'))
  validateFile(input.file)
  return { ...input, description: validateDescription(input.description) }
}
