import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import type { Alerts } from '@/domain/alerts/Alert'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type Deps = Pick<Container, 'listDeadlineAlerts'>

const EMPTY: Alerts = { items: [], overdue: 0, dueSoon: 0, stale: 0, dueSoonDays: 3, staleDays: 7 }

/** Alertas de prazo (tarefas vencendo/vencidas e projetos parados), atualizados de tempos em tempos. */
export function useDeadlineAlerts(deps: Deps, intervalMs = 5 * 60_000) {
  const alerts = ref<Alerts>(EMPTY)
  const failed = ref(false)
  let timer: ReturnType<typeof setInterval> | undefined

  /** Falha de rede ou resposta fora do formato mantém o que já estava na tela e marca o erro. */
  async function refresh() {
    try {
      const result = await deps.listDeadlineAlerts.execute()
      if (!Array.isArray(result?.items)) throw new Error(tl('Resposta de alertas inválida'))
      alerts.value = result
      failed.value = false
    } catch {
      failed.value = true
    }
  }

  onMounted(() => {
    void refresh()
    if (intervalMs > 0) timer = setInterval(() => { void refresh() }, intervalMs)
  })
  onBeforeUnmount(() => clearInterval(timer))

  const total = computed(() => alerts.value.items.length)
  return { alerts, total, failed, refresh }
}
