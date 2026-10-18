import type { DashboardOverview } from '@/domain/dashboard/DashboardOverview'
import type { DashboardRepository } from '@/domain/dashboard/DashboardRepository'

export class GetDashboardOverview {
  constructor(private readonly repository: DashboardRepository) {}

  execute(): Promise<DashboardOverview> {
    return this.repository.getOverview()
  }
}
