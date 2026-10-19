import type { ChecklistInput, ChecklistItem } from './Checklist'

/** Toda operação devolve o checklist atualizado da tarefa. */
export interface ChecklistRepository {
  list(projectId: string, taskId: string): Promise<ChecklistItem[]>
  add(projectId: string, taskId: string, input: ChecklistInput): Promise<ChecklistItem[]>
  update(projectId: string, itemId: string, input: ChecklistInput): Promise<ChecklistItem[]>
  remove(projectId: string, itemId: string): Promise<ChecklistItem[]>
}
