import { ref } from 'vue'
import { todayISO } from '@/domain/schedules/dates'
import type { ProjectInsights } from '@/application/insights/GetProjectInsights'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

export function useProjectInsights(deps: Pick<Container, 'getProjectInsights'>, projectId: string) {
  const insights = ref<ProjectInsights | null>(null)
  const loading = ref(true)
  const error = ref('')
  const updatedAt = ref<Date | null>(null)

  async function load() {
    loading.value = true
    error.value = ''
    try {
      insights.value = await deps.getProjectInsights.execute(projectId, todayISO())
      updatedAt.value = new Date()
    } catch (e) {
      error.value = e instanceof Error ? e.message : tl('Não foi possível carregar o dashboard.')
    } finally {
      loading.value = false
    }
  }

  return { insights, loading, error, updatedAt, load }
}
