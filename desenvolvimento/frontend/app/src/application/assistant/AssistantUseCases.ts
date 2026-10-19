import { validateAssistantRun, type ApplyAdjustmentResult, type ApplyPlanResult, type AssistantResult, type AssistantRunInput, type SchedulePlan, type ScheduleAdjustment } from '@/domain/ai/Assistant'
import type { AssistantRepository } from '@/domain/ai/AssistantRepository'
import { DomainError } from '@/domain/shared/DomainError'
import { L } from '../../domain/shared/Localization'

export class RunAssistant {
  constructor(private readonly repository: AssistantRepository) {}
  execute(input: AssistantRunInput): Promise<AssistantResult> {
    return this.repository.run(validateAssistantRun(input))
  }
}

export class ApplySchedulePlan {
  constructor(private readonly repository: AssistantRepository) {}
  execute(projectId: string | null, plan: SchedulePlan): Promise<ApplyPlanResult> {
    if (!projectId) throw new DomainError(L('Escolha o projeto onde o cronograma será criado.'))
    if (!plan.tasks.length) throw new DomainError(L('A proposta está vazia.'))
    return this.repository.applyPlan(projectId, plan)
  }
}

/** Aplica ao cronograma UM ajuste aprovado pelo gerente (nunca em lote). */
export class ApplyScheduleAdjustment {
  constructor(private readonly repository: AssistantRepository) {}
  execute(projectId: string | null, adjustment: ScheduleAdjustment): Promise<ApplyAdjustmentResult> {
    if (!projectId) throw new DomainError(L('Escolha o projeto da revisão.'))
    return this.repository.applyAdjustment(projectId, adjustment)
  }
}
