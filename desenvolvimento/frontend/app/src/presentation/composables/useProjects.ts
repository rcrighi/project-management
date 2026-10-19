import { computed, ref } from 'vue'
import type { Paged, Project, ProjectGroup, ProjectInput } from '@/domain/projects/Project'
import { buildGroupTree } from '@/domain/projects/ProjectRules'
import type { Container } from '@/infrastructure/di/container'
import { translate as tr, translateLiteral as tl } from '../i18n'

type ProjectDeps = Pick<
  Container,
  'listProjects' | 'saveProject' | 'deleteProject' | 'moveProject' | 'duplicateProject' | 'listProjectGroups' | 'createProjectGroup' | 'deleteProjectGroup'
>

export function useProjects(deps: ProjectDeps) {
  const groups = ref<ProjectGroup[]>([])
  const tree = computed(() => buildGroupTree(groups.value))
  const result = ref<Paged<Project>>({ items: [], total: 0, page: 1, pageSize: 10 })
  const search = ref('')
  const groupId = ref<string | null>(null)
  const page = ref(1)
  const pageSize = ref(10)
  const loading = ref(false)
  const error = ref('')
  const notice = ref('')

  const message = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)

  async function loadGroups() {
    try {
      groups.value = await deps.listProjectGroups.execute()
    } catch (e) {
      error.value = message(e, tl('Não foi possível carregar os grupos.'))
    }
  }

  async function load() {
    loading.value = true
    error.value = ''
    try {
      result.value = await deps.listProjects.execute({ search: search.value, groupId: groupId.value, page: page.value, pageSize: pageSize.value })
    } catch (e) {
      error.value = message(e, tl('Não foi possível carregar os projetos.'))
    } finally {
      loading.value = false
    }
  }

  const reset = () => { page.value = 1; return load() }
  const setSearch = (value: string) => { search.value = value; return reset() }
  const selectGroup = (id: string | null) => { groupId.value = id; return reset() }
  const setPageSize = (size: number) => { pageSize.value = size; return reset() }
  const goToPage = (n: number) => { page.value = n; return load() }

  /** Executa uma gravação e recarrega a lista; devolve true em caso de sucesso. */
  async function mutate(success: string, fallback: string, action: () => Promise<void>, reloadGroups = false): Promise<boolean> {
    error.value = ''
    notice.value = ''
    try {
      await action()
      notice.value = success
      if (reloadGroups) await loadGroups()
      await load()
      return true
    } catch (e) {
      error.value = message(e, fallback)
      return false
    }
  }

  const saveProject = (id: string | null, input: ProjectInput) =>
    mutate(tr(id ? 'projects.updatedMsg' : 'projects.createdMsg', { name: input.name.trim() }), tl('Não foi possível salvar o projeto.'), async () => {
      await deps.saveProject.execute(id, input)
    })

  const deleteProject = (p: Project) =>
    mutate(tr('projects.oProjetoNameFoiExcluido', { name: p.name }), tl('Não foi possível excluir o projeto.'), async () => {
      await deps.deleteProject.execute(p.id)
      // volta uma página se a atual ficou vazia
      if (result.value.items.length === 1 && page.value > 1) page.value -= 1
    })

  const moveProject = (p: Project, target: string | null) =>
    mutate(tr('projects.oProjetoNameFoiMovido', { name: p.name }), tl('Não foi possível mover o projeto.'), async () => {
      await deps.moveProject.execute(p.id, target)
    })

  const duplicateProject = (p: Project, name: string | null, shiftDays: number) =>
    mutate(tr('projects.oProjetoNameFoiDuplicado', { name: p.name }), tl('Não foi possível duplicar o projeto.'), async () => {
      await deps.duplicateProject.execute(p.id, name, shiftDays)
    })

  const createGroup = (name: string, parentId: string | null) =>
    mutate(tr('projects.oGrupoNFoiCriado', { n: name.trim() }), tl('Não foi possível criar o grupo.'), async () => {
      await deps.createProjectGroup.execute(name, parentId)
    }, true)

  /** Exclui um grupo vazio; se ele estava selecionado, volta para "Todos os Projetos". */
  const deleteGroup = (g: ProjectGroup) =>
    mutate(tr('projects.oGrupoNameFoiExcluido', { name: g.name }), tl('Não foi possível excluir o grupo.'), async () => {
      await deps.deleteProjectGroup.execute(g.id)
      if (groupId.value === g.id) { groupId.value = null; page.value = 1 }
    }, true)

  return {
    groups, tree, result, search, groupId, page, pageSize, loading, error, notice,
    loadGroups, load, setSearch, selectGroup, setPageSize, goToPage, saveProject, deleteProject, moveProject, duplicateProject, createGroup, deleteGroup,
  }
}
