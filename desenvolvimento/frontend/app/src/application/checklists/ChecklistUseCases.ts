import { validateChecklistInput, type ChecklistInput, type ChecklistItem } from '@/domain/checklists/Checklist'
import type { ChecklistRepository } from '@/domain/checklists/ChecklistRepository'

export class ListTaskChecklist {
  constructor(private readonly repository: ChecklistRepository) {}
  execute(projectId: string, taskId: string): Promise<ChecklistItem[]> {
    return this.repository.list(projectId, taskId)
  }
}

export class AddChecklistItem {
  constructor(private readonly repository: ChecklistRepository) {}
  execute(projectId: string, taskId: string, input: ChecklistInput): Promise<ChecklistItem[]> {
    return this.repository.add(projectId, taskId, validateChecklistInput(input))
  }
}

export class UpdateChecklistItem {
  constructor(private readonly repository: ChecklistRepository) {}
  execute(projectId: string, itemId: string, input: ChecklistInput): Promise<ChecklistItem[]> {
    return this.repository.update(projectId, itemId, validateChecklistInput(input))
  }
}

export class DeleteChecklistItem {
  constructor(private readonly repository: ChecklistRepository) {}
  execute(projectId: string, itemId: string): Promise<ChecklistItem[]> {
    return this.repository.remove(projectId, itemId)
  }
}
