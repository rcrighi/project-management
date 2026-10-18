import { ref } from 'vue'
import type { Resource } from '@/domain/resources/Resource'
import type { Container } from '@/infrastructure/di/container'

type Deps = Pick<Container, 'listResources' | 'saveResource'>

/** Recursos cadastrados do projeto, usados pelo seletor de recursos das tarefas (cronograma e board). */
export function useProjectResources(deps: Deps, projectId: string) {
  const registered = ref<Resource[]>([])
  const byName = (a: Resource, b: Resource) => a.name.localeCompare(b.name, 'pt-BR')

  async function load() {
    try {
      const list = await deps.listResources.execute(projectId)
      registered.value = Array.isArray(list) ? list : []
    } catch { /* sem sugestões de recursos */ }
  }

  /** Cadastro rápido: só o nome; o valor por hora fica em 0 até ser informado no cadastro de recursos. */
  async function quickCreate(name: string): Promise<Resource> {
    const created = await deps.saveResource.execute(projectId, null, { name, role: '', hourlyRate: 0 })
    registered.value = [...registered.value.filter((r) => r.id !== created.id), created].sort(byName)
    return created
  }

  return { registered, load, quickCreate }
}
