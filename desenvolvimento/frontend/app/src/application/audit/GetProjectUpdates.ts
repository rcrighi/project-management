import type { AuditRepository } from '@/domain/audit/AuditRepository'
import { analyzeUpdates, type ProjectUpdates } from '@/domain/audit/UpdateFreshness'
import { analyze } from '@/domain/insights/ProjectAnalytics'
import type { ProgressRepository } from '@/domain/insights/ProgressRepository'
import type { ScheduleRepository } from '@/domain/schedules/ScheduleRepository'

/** Situação das atualizações do projeto: última alteração e atividades sem atualização. */
export class GetProjectUpdates {
  constructor(
    private readonly schedules: ScheduleRepository,
    private readonly progress: ProgressRepository,
    private readonly audit: AuditRepository,
  ) {}

  async execute(projectId: string, today: string): Promise<ProjectUpdates & { projectName: string }> {
    const schedule = await this.schedules.get(projectId)
    const [history, entries] = await Promise.all([this.progress.history(projectId), this.audit.projectHistory(projectId)])
    const { insights } = analyze(schedule, history, today)
    return { ...analyzeUpdates(insights, entries, today), projectName: schedule.projectName }
  }
}
