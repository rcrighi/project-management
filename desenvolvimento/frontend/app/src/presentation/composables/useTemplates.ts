import { ref } from 'vue'
import type { Project } from '@/domain/projects/Project'
import type { CreateFromTemplateInput, ProjectTemplate, SaveTemplateInput } from '@/domain/templates/Template'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type TemplateDeps = Pick<Container, 'listTemplates' | 'saveProjectAsTemplate' | 'deleteTemplate' | 'createProjectFromTemplate'>

export function useTemplates(deps: TemplateDeps) {
  const templates = ref<ProjectTemplate[]>([])
  const loading = ref(false)
  const error = ref('')

  const message = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)

  async function load() {
    loading.value = true
    error.value = ''
    try {
      templates.value = await deps.listTemplates.execute()
    } catch (e) {
      error.value = message(e, tl('Não foi possível carregar os modelos.'))
    } finally {
      loading.value = false
    }
  }

  async function run<T>(fallback: string, action: () => Promise<T>): Promise<T | null> {
    error.value = ''
    try {
      return await action()
    } catch (e) {
      error.value = message(e, fallback)
      return null
    }
  }

  const saveFromProject = async (project: Project, input: SaveTemplateInput) =>
    (await run(tl('Não foi possível salvar o modelo.'), () => deps.saveProjectAsTemplate.execute(project.id, input))) !== null

  async function remove(template: ProjectTemplate) {
    const ok = (await run(tl('Não foi possível excluir o modelo.'), async () => { await deps.deleteTemplate.execute(template.id); return true })) === true
    if (ok) await load()
    return ok
  }

  const createProject = (template: ProjectTemplate, input: CreateFromTemplateInput) =>
    run(tl('Não foi possível criar o projeto a partir do modelo.'), () => deps.createProjectFromTemplate.execute(template.id, input))

  return { templates, loading, error, load, saveFromProject, remove, createProject }
}
