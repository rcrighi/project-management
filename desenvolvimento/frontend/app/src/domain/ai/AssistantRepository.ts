import type { ApplyAdjustmentResult, ApplyPlanResult, AssistantResult, AssistantRunInput, SchedulePlan, ScheduleAdjustment } from './Assistant'

export interface AssistantRepository {
  run(input: AssistantRunInput): Promise<AssistantResult>
  applyPlan(projectId: string, plan: SchedulePlan): Promise<ApplyPlanResult>
  applyAdjustment(projectId: string, adjustment: ScheduleAdjustment): Promise<ApplyAdjustmentResult>
}
