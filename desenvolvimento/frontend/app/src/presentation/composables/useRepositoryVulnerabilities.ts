import { computed, ref } from 'vue'
import { summarizeVulnerabilities, type RepositoryVulnerability } from '@/domain/sourceControl/Vulnerability'
import type { Container } from '@/infrastructure/di/container'

type Deps = Pick<Container, 'getRepositoryVulnerabilities'>

export function useRepositoryVulnerabilities(deps: Deps, projectId: string) {
  const items = ref<RepositoryVulnerability[]>([])
  const loading = ref(false)
  const loaded = ref(false)
  const error = ref('')
  const overview = computed(() => summarizeVulnerabilities(items.value))

  async function load() {
    loading.value = true
    error.value = ''
    try {
      const result = await deps.getRepositoryVulnerabilities.execute(projectId)
      items.value = Array.isArray(result) ? result : [] // resposta fora do formato não derruba a página
    } catch (e) {
      error.value = e instanceof Error ? e.message : 'Não foi possível consultar as vulnerabilidades.'
    } finally {
      loading.value = false
      loaded.value = true
    }
  }

  return { items, overview, loading, loaded, error, load }
}
