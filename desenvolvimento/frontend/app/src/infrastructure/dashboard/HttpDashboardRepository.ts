import type { CustomerRepository } from '@/domain/customers/CustomerRepository'
import { emptyOverview, type DashboardOverview } from '@/domain/dashboard/DashboardOverview'
import type { DashboardRepository } from '@/domain/dashboard/DashboardRepository'

/**
 * Hoje a API só expõe clientes; os demais indicadores (fluxos, micro-serviços,
 * integrações, UIs e parâmetros) permanecem em zero até existirem os módulos no backend.
 */
export class HttpDashboardRepository implements DashboardRepository {
  constructor(private readonly customers: CustomerRepository) {}

  async getOverview(): Promise<DashboardOverview> {
    const customers = await this.customers.list()
    return { ...emptyOverview(), customers: { active: customers.length, total: customers.length } }
  }
}
