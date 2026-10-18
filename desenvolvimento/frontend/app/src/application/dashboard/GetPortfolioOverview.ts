import { buildPortfolio, type PortfolioEntry, type PortfolioOverview } from '@/domain/dashboard/PortfolioOverview'
import type { Project } from '@/domain/projects/Project'
import type { ProjectInsights } from '../insights/GetProjectInsights'

interface ListProjectsPort {
  execute(query: { search: string; groupId: string | null; page: number; pageSize: number }): Promise<{ items: Project[] }>
}
interface InsightsPort {
  execute(projectId: string, today: string): Promise<ProjectInsights>
}

const PAGE_SIZE = 100

/** Reúne todos os projetos e a análise de cada um numa visão executiva do portfólio. */
export class GetPortfolioOverview {
  constructor(
    private readonly projects: ListProjectsPort,
    private readonly insights: InsightsPort,
  ) {}

  async execute(today: string): Promise<PortfolioOverview> {
    const { items } = await this.projects.execute({ search: '', groupId: null, page: 1, pageSize: PAGE_SIZE })
    const entries: PortfolioEntry[] = await Promise.all(
      items.map(async (project) => {
        try {
          return { project, analytics: (await this.insights.execute(project.id, today)).analytics }
        } catch {
          return { project, analytics: null }
        }
      }),
    )
    return buildPortfolio(entries, today)
  }
}
