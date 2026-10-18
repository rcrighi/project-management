import type { ApplyAdjustmentResult, ApplyPlanResult, AssistantResult, AssistantRunInput, SchedulePlan, ScheduleAdjustment } from '@/domain/ai/Assistant'
import type { AssistantRepository } from '@/domain/ai/AssistantRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpAssistantRepository implements AssistantRepository {
  constructor(private readonly http: HttpClient) {}

  run(input: AssistantRunInput): Promise<AssistantResult> {
    return this.http.request('POST', '/api/ai/assistant/run', input)
  }
  applyAdjustment(projectId: string, adjustment: ScheduleAdjustment): Promise<ApplyAdjustmentResult> {
    return this.http.request('POST', '/api/ai/assistant/schedule/adjustments/apply', { projectId, adjustment })
  }
  applyPlan(projectId: string, plan: SchedulePlan): Promise<ApplyPlanResult> {
    return this.http.request('POST', '/api/ai/assistant/schedule/apply', { projectId, plan })
  }
}
