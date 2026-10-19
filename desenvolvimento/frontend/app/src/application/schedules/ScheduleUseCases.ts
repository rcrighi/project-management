import { validateShiftDays } from '@/domain/shared/DateShift'
import { DomainError } from '@/domain/shared/DomainError'
import type { MoveDirection, NewTask, Schedule, TaskUpdate } from '@/domain/schedules/Schedule'
import { MAX_DURATION_DAYS } from '@/domain/schedules/Schedule'
import type { ScheduleRepository } from '@/domain/schedules/ScheduleRepository'
import { validateImpact, validateImpactReason, type ImpactInput, type ImpactReason } from '@/domain/impacts/Impact'
import { validateColumns, type ColumnDraft } from '@/domain/boards/BoardRules'
import { validatePercent, validateTaskName } from '@/domain/schedules/ScheduleRules'
import { L, LF } from '../../domain/shared/Localization'

export class GetSchedule {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string): Promise<Schedule> {
    return this.repository.get(projectId)
  }
}

export class AddScheduleTask {
  constructor(private readonly repository: ScheduleRepository) {}
  async execute(projectId: string, task: NewTask): Promise<Schedule> {
    if (task.durationDays < 0 || task.durationDays > MAX_DURATION_DAYS) throw new DomainError(LF('A duração deve estar entre 0 e {MAX_DURATION_DAYS} dias.', { MAX_DURATION_DAYS }))
    return this.repository.addTask(projectId, task)
  }
}

export class UpdateScheduleTask {
  constructor(private readonly repository: ScheduleRepository) {}
  async execute(projectId: string, taskId: string, update: TaskUpdate): Promise<Schedule> {
    const valid = { ...update, name: validateTaskName(update.name), percentComplete: validatePercent(update.percentComplete) }
    if (valid.durationDays < 0 || valid.durationDays > MAX_DURATION_DAYS) throw new DomainError(LF('A duração deve estar entre 0 e {MAX_DURATION_DAYS} dias.', { MAX_DURATION_DAYS }))
    if (!/^\d{4}-\d{2}-\d{2}$/.test(valid.start)) throw new DomainError(L('Data de início inválida.'))
    return this.repository.updateTask(projectId, taskId, valid)
  }
}

export class DeleteScheduleTask {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string, taskId: string): Promise<Schedule> {
    return this.repository.deleteTask(projectId, taskId)
  }
}

export class DuplicateScheduleTask {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string, taskId: string, shiftDays: number): Promise<Schedule> {
    return this.repository.duplicateTask(projectId, taskId, validateShiftDays(shiftDays))
  }
}

export class IndentScheduleTask {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string, taskId: string): Promise<Schedule> {
    return this.repository.indent(projectId, taskId)
  }
}

export class OutdentScheduleTask {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string, taskId: string): Promise<Schedule> {
    return this.repository.outdent(projectId, taskId)
  }
}

export class MoveScheduleTask {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string, taskId: string, direction: MoveDirection): Promise<Schedule> {
    return this.repository.move(projectId, taskId, direction)
  }
}

export class SetScheduleTaskColumn {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string, taskId: string, columnId: string): Promise<Schedule> {
    return this.repository.setColumn(projectId, taskId, columnId)
  }
}

export class ConfigureBoard {
  constructor(private readonly repository: ScheduleRepository) {}
  async execute(projectId: string, columns: ColumnDraft[], reassign: Record<string, string> = {}): Promise<Schedule> {
    return this.repository.configureBoard(projectId, validateColumns(columns), reassign)
  }
}

export class AddTaskImpact {
  constructor(private readonly repository: ScheduleRepository) {}
  async execute(projectId: string, taskId: string, input: ImpactInput): Promise<Schedule> {
    return this.repository.addImpact(projectId, taskId, validateImpact(input))
  }
}

export class UpdateTaskImpact {
  constructor(private readonly repository: ScheduleRepository) {}
  async execute(projectId: string, impactId: string, input: ImpactInput, resolved: boolean): Promise<Schedule> {
    return this.repository.updateImpact(projectId, impactId, validateImpact(input), resolved)
  }
}

export class DeleteTaskImpact {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string, impactId: string): Promise<Schedule> {
    return this.repository.deleteImpact(projectId, impactId)
  }
}

export class ListImpactReasons {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string): Promise<ImpactReason[]> {
    return this.repository.listImpactReasons(projectId)
  }
}

export class AddImpactReason {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string, name: string): Promise<ImpactReason[]> {
    return this.repository.addImpactReason(projectId, validateImpactReason(name))
  }
}

export class UpdateImpactReason {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string, reasonId: string, name: string): Promise<ImpactReason[]> {
    return this.repository.updateImpactReason(projectId, reasonId, validateImpactReason(name))
  }
}

export class DeleteImpactReason {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string, reasonId: string): Promise<ImpactReason[]> {
    return this.repository.deleteImpactReason(projectId, reasonId)
  }
}

export class SaveScheduleBaseline {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string): Promise<Schedule> {
    return this.repository.saveBaseline(projectId)
  }
}

export class ClearScheduleBaseline {
  constructor(private readonly repository: ScheduleRepository) {}
  execute(projectId: string): Promise<Schedule> {
    return this.repository.clearBaseline(projectId)
  }
}
