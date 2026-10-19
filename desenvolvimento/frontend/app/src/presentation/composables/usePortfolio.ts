import { onBeforeUnmount, ref } from 'vue'
import { todayISO } from '@/domain/schedules/dates'
import { emptyPortfolio } from '@/domain/dashboard/PortfolioOverview'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

const AUTO_REFRESH_MS = 60_000

export function usePortfolio(deps: Pick<Container, 'getPortfolioOverview'>) {
  const overview = ref(emptyPortfolio())
  const loading = ref(false)
  const loaded = ref(false)
  const error = ref<string | null>(null)
  const updatedAt = ref<Date | null>(null)
  let timer: ReturnType<typeof setInterval> | undefined

  async function refresh() {
    if (loading.value) return
    loading.value = true
    error.value = null
    try {
      overview.value = await deps.getPortfolioOverview.execute(todayISO())
      updatedAt.value = new Date()
      loaded.value = true
    } catch (e) {
      error.value = e instanceof Error ? e.message : tl('Não foi possível carregar o portfólio.')
    } finally {
      loading.value = false
    }
  }

  /** Atualiza sozinho enquanto a aba está visível. */
  function startAutoRefresh() {
    stopAutoRefresh()
    timer = setInterval(() => { if (!document.hidden) void refresh() }, AUTO_REFRESH_MS)
  }
  function stopAutoRefresh() {
    if (timer) clearInterval(timer)
    timer = undefined
  }
  onBeforeUnmount(stopAutoRefresh)

  return { overview, loading, loaded, error, updatedAt, refresh, startAutoRefresh, stopAutoRefresh }
}
