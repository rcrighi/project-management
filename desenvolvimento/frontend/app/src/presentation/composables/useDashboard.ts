import { ref } from 'vue'
import { emptyOverview } from '@/domain/dashboard/DashboardOverview'
import type { Container } from '@/infrastructure/di/container'

type DashboardDeps = Pick<Container, 'getDashboardOverview'>

export function useDashboard(deps: DashboardDeps) {
  const overview = ref(emptyOverview())
  const loading = ref(false)
  const error = ref<string | null>(null)
  const updatedAt = ref<Date | null>(null)

  async function refresh() {
    loading.value = true
    error.value = null
    try {
      overview.value = await deps.getDashboardOverview.execute()
      updatedAt.value = new Date()
    } catch (e) {
      error.value = e instanceof Error ? e.message : 'Serviço indisponível'
    } finally {
      loading.value = false
    }
  }

  return { overview, loading, error, updatedAt, refresh }
}
