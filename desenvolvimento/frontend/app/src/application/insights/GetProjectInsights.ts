import { analyze, type Analytics } from '@/domain/insights/ProjectAnalytics'
import type { ProgressRepository } from '@/domain/insights/ProgressRepository'
import type { ScheduleRepository } from '@/domain/schedules/ScheduleRepository'
import type { Schedule } from '@/domain/schedules/Schedule'

export interface ProjectInsights {
  schedule: Schedule
  analytics: Analytics
}

/** Carrega cronograma e histórico e produz a análise de andamento do projeto. */
export class GetProjectInsights {
  constructor(
    private readonly schedules: ScheduleRepository,
    private readonly progress: ProgressRepository,
  ) {}

  async execute(projectId: string, today: string): Promise<ProjectInsights> {
    // O cronograma primeiro: a leitura registra o retrato de hoje, que o histórico já deve incluir.
    const schedule = await this.schedules.get(projectId)
    const history = await this.progress.history(projectId)
    return { schedule, analytics: analyze(schedule, history, today) }
  }
}
