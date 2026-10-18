import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import {
  CreateProjectGroup, DeleteProject, DeleteProjectGroup, ListProjectGroups, ListProjects, MoveProject, SaveProject, DuplicateProject,
} from '@/application/projects/ProjectUseCases'
import type { Paged, Project, ProjectGroup, ProjectInput, ProjectQuery } from '@/domain/projects/Project'
import type { ProjectRepository } from '@/domain/projects/ProjectRepository'
import DuplicateDialog from '@/presentation/components/DuplicateDialog.vue'
import FilterBar from '@/presentation/components/FilterBar.vue'
import GroupTreeItem from '@/presentation/components/GroupTreeItem.vue'
import PaginationFooter from '@/presentation/components/PaginationFooter.vue'
import { useProjects } from '@/presentation/composables/useProjects'

class FakeProjectRepository implements ProjectRepository {
  projects: Project[] = []
  groups: ProjectGroup[] = []
  calls: string[] = []
  lastQuery?: ProjectQuery
  private seq = 0

  async list(q: ProjectQuery): Promise<Paged<Project>> {
    this.lastQuery = q
    const all = this.projects.filter((p) => p.name.toLowerCase().includes(q.search.toLowerCase()) && (!q.groupId || p.groupId === q.groupId))
    return { items: all.slice((q.page - 1) * q.pageSize, q.page * q.pageSize), total: all.length, page: q.page, pageSize: q.pageSize }
  }
  async create(i: ProjectInput) { this.calls.push('create'); const p = { ...i, id: String(++this.seq), groupName: null, createdAt: '' }; this.projects.push(p); return p }
  async update(id: string, i: ProjectInput) { this.calls.push('update'); const p = { ...i, id, groupName: null, createdAt: '' }; this.projects = this.projects.map((x) => (x.id === id ? p : x)); return p }
  async move(id: string, groupId: string | null) { this.calls.push('move'); const p = this.projects.find((x) => x.id === id)!; p.groupId = groupId; return p }
  lastDuplicate?: { id: string; name: string | null; shiftDays: number }
  async duplicate(id: string, name: string | null, shiftDays: number) {
    this.calls.push('duplicate'); this.lastDuplicate = { id, name, shiftDays }
    const src = this.projects.find((x) => x.id === id)!
    const p = { ...src, id: String(++this.seq), name: name ?? `${src.name} (cópia)` }; this.projects.push(p); return p
  }
  async remove(id: string) { this.calls.push('remove'); this.projects = this.projects.filter((x) => x.id !== id) }
  async listGroups() { return this.groups }
  async removeGroup(id: string) {
    this.calls.push('removeGroup')
    if (this.groups.some((g) => g.parentId === id) || this.projects.some((p) => p.groupId === id)) throw new Error('O grupo não está vazio.')
    this.groups = this.groups.filter((g) => g.id !== id)
  }
  async createGroup(name: string, parentId: string | null) { this.calls.push('group'); const g = { id: `g${++this.seq}`, name, parentId }; this.groups.push(g); return g }
}

const deps = (repo = new FakeProjectRepository()) => ({
  repo,
  listProjects: new ListProjects(repo),
  saveProject: new SaveProject(repo),
  deleteProject: new DeleteProject(repo),
  moveProject: new MoveProject(repo),
  duplicateProject: new DuplicateProject(repo),
  listProjectGroups: new ListProjectGroups(repo),
  createProjectGroup: new CreateProjectGroup(repo),
  deleteProjectGroup: new DeleteProjectGroup(repo),
})

const input = (name: string): ProjectInput => ({ name, type: 'Web', version: '1.0', status: 'Planned', groupId: null, plannedValue: 0, returnValue: 0 })

describe('useProjects', () => {
  it('cria, edita, move e exclui recarregando a lista', async () => {
    const d = deps()
    const s = useProjects(d)
    expect(await s.saveProject(null, input('Alfa'))).toBe(true)
    expect(s.notice.value).toBe('O projeto "Alfa" foi criado.')
    expect(s.result.value.total).toBe(1)

    await s.saveProject('1', input('Alfa 2'))
    expect(s.result.value.items[0].name).toBe('Alfa 2')

    await s.moveProject(s.result.value.items[0], 'g9')
    expect(d.repo.projects[0].groupId).toBe('g9')

    await s.deleteProject(s.result.value.items[0])
    expect(s.result.value.total).toBe(0)
  })

  it('valida antes de gravar e expõe o erro', async () => {
    const d = deps()
    const s = useProjects(d)
    expect(await s.saveProject(null, input(' '))).toBe(false)
    expect(s.error.value).toBe('O nome do projeto é obrigatório.')
    expect(d.repo.calls).toEqual([])
  })

  it('busca, filtro por grupo e paginação voltam para a página 1', async () => {
    const d = deps()
    for (let i = 1; i <= 12; i++) d.repo.projects.push({ ...input(`P${i}`), id: String(i), groupName: null, createdAt: '' })
    const s = useProjects(d)
    await s.load()
    expect(s.result.value.items).toHaveLength(10)
    await s.goToPage(2)
    expect(s.result.value.items).toHaveLength(2)
    await s.setSearch('p1')
    expect(s.page.value).toBe(1)
    expect(d.repo.lastQuery).toMatchObject({ search: 'p1', page: 1 })
    await s.setPageSize(25)
    expect(d.repo.lastQuery?.pageSize).toBe(25)
    await s.selectGroup('g1')
    expect(d.repo.lastQuery?.groupId).toBe('g1')
  })

  it('cria grupos e atualiza a árvore', async () => {
    const s = useProjects(deps())
    expect(await s.createGroup(' Core ', null)).toBe(true)
    expect(s.tree.value.map((n) => n.name)).toEqual(['Core'])
    expect(await s.createGroup(' ', null)).toBe(false)
  })

  it('exclui grupo vazio, volta para "todos" se estava selecionado e mostra o motivo quando não está vazio', async () => {
    const d = deps()
    d.repo.groups.push({ id: 'g1', name: 'Vazio', parentId: null }, { id: 'g2', name: 'Cheio', parentId: null })
    d.repo.projects.push({ ...input('Preso'), groupId: 'g2', id: '1', groupName: 'Cheio', createdAt: '' })
    const s = useProjects(d)
    await s.loadGroups()
    await s.selectGroup('g1')

    expect(await s.deleteGroup(d.repo.groups[0])).toBe(true)
    expect(s.notice.value).toBe('O grupo "Vazio" foi excluído.')
    expect(s.groupId.value).toBeNull()
    expect(s.tree.value.map((n) => n.name)).toEqual(['Cheio'])

    expect(await s.deleteGroup(d.repo.groups[0])).toBe(false)
    expect(s.error.value).toBe('O grupo não está vazio.')
    expect(s.tree.value.map((n) => n.name)).toEqual(['Cheio'])
  })

  it('volta uma página ao excluir o último item da página', async () => {
    const d = deps()
    for (let i = 1; i <= 11; i++) d.repo.projects.push({ ...input(`P${i}`), id: String(i), groupName: null, createdAt: '' })
    const s = useProjects(d)
    await s.goToPage(2)
    await s.deleteProject(s.result.value.items[0])
    expect(s.page.value).toBe(1)
    expect(s.result.value.items).toHaveLength(10)
  })
})

describe('GroupTreeItem', () => {
  const node = { id: 'a', name: 'Plataforma', parentId: null, children: [{ id: 'b', name: 'API', parentId: 'a', children: [] }] }

  it('mostra filhos, recolhe e emite seleção, subgrupo e drop', async () => {
    const w = mount(GroupTreeItem, { props: { node, selectedId: null } })
    expect(w.text()).toContain('API')
    await w.find('[data-test=group-select]').trigger('click')
    await w.find('[data-test=group-add-sub]').trigger('click')
    await w.find('[data-test=group-row]').trigger('drop')
    expect(w.emitted('select')?.[0]).toEqual(['a'])
    expect(w.emitted('add-subgroup')?.[0]).toEqual(['a'])
    await w.find('[data-test=group-delete]').trigger('click')
    expect(w.emitted('drop-project')?.[0]).toEqual(['a'])
    expect(w.emitted('delete-group')?.[0]).toEqual(['a'])
    await w.find('[data-test=group-toggle]').trigger('click')
    expect(w.text()).not.toContain('API')
  })
})

describe('PaginationFooter', () => {
  it('formata o total e navega entre páginas', async () => {
    const w = mount(PaginationFooter, { props: { total: 95, page: 2, pageSize: 10 } })
    expect(w.find('[data-test=total]').text()).toBe('Total de registros: 00095')
    expect(w.findAll('[data-test=page-number]').map((b) => b.text())).toEqual(['1', '2', '3', '4', '5'])
    await w.find('[data-test=page-next]').trigger('click')
    await w.find('[data-test=page-last]').trigger('click')
    await w.find('[data-test=page-size]').setValue('50')
    expect(w.emitted('update:page')).toEqual([[3], [10]])
    expect(w.emitted('update:pageSize')?.[0]).toEqual([50])
  })

  it('desabilita anterior/primeira na primeira página e próxima/última na última', () => {
    const first = mount(PaginationFooter, { props: { total: 5, page: 1, pageSize: 10 } })
    for (const t of ['page-first', 'page-prev', 'page-next', 'page-last']) expect(first.find(`[data-test=${t}]`).attributes('disabled')).toBeDefined()
  })
})

describe('FilterBar', () => {
  it('emite o texto e recolhe o corpo', async () => {
    const w = mount(FilterBar, { props: { modelValue: '', placeholder: 'Buscar' } })
    await w.find('[data-test=search]').setValue('erp')
    expect(w.emitted('update:modelValue')?.[0]).toEqual(['erp'])
    await w.find('[data-test=filter-toggle]').trigger('click')
    expect(w.find('[data-test=filter-body]').exists()).toBe(false)
  })
})

describe('ProjectsView', () => {
  it('lista projetos da API, preenche linhas vazias e abre o modal de criação', async () => {
    const page = { items: [{ id: '1', name: 'Portal', type: 'Web', version: '2.1', status: 'InProgress', groupId: null, groupName: null, createdAt: '' }], total: 1, page: 1, pageSize: 10 }
    vi.stubGlobal('fetch', vi.fn().mockImplementation(async (url: string) =>
      new Response(JSON.stringify(url.includes('/api/projects') ? page : url.includes('project-groups') || url.includes('project-templates') ? [] : url.includes('/api/alerts') ? { items: [], overdue: 0, dueSoon: 0, stale: 0, dueSoonDays: 3, staleDays: 7 } : { appName: 'Project Management' }), { status: 200, headers: { 'Content-Type': 'application/json' } })))
    const { default: ProjectsView } = await import('@/presentation/views/ProjectsView.vue')
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/', component: ProjectsView }, { path: '/projetos/:id/:view', component: { template: '<i/>' } }] })
    const w = mount(ProjectsView, { global: { plugins: [router], stubs: { RouterLink: true } }, attachTo: document.body })
    await flushPromises()

    expect(w.text()).toContain('Cadastro de Projetos')
    expect(w.findAll('[data-test=project-row]')).toHaveLength(1)
    expect(w.text()).toContain('Portal')
    expect(w.text()).toContain('Em andamento')
    expect(w.findAll('.empty-row')).toHaveLength(7)
    expect(w.find('[data-test=total]').text()).toBe('Total de registros: 00001')

    const order = w.findAll('[data-test=project-row] .row-action-btn').map((b) => b.attributes('title'))
    expect(order).toEqual(['Editar', 'Duplicar', 'Salvar como modelo', 'Menu', 'Excluir'])

    // o painel de menu reúne os demais atalhos do projeto
    const goTo = async (test: string, path: string) => {
      await w.find('[data-test=menu-project]').trigger('click')
      expect(document.querySelector('[data-test=project-menu-name]')!.textContent).toBe('Portal')
      document.querySelector<HTMLButtonElement>(`[data-test=${test}]`)!.click()
      await flushPromises()
      expect(router.currentRoute.value.path).toBe(path)
      expect(document.querySelector('[data-test=project-menu]')).toBeNull() // fecha ao escolher
      await router.push('/')
    }
    await goTo('schedule-project', '/projetos/1/cronograma')
    await goTo('board-project', '/projetos/1/board')
    await goTo('dashboard-project', '/projetos/1/dashboard')
    await goTo('resources-project', '/projetos/1/recursos')
    await goTo('expenses-project', '/projetos/1/custos')
    await goTo('notifications-project', '/projetos/1/notificacoes')

    // "Adicionar Projeto" abre primeiro o painel de escolha (em branco ou modelo)
    await w.find('[data-test=add-project]').trigger('click')
    await flushPromises()
    expect(document.querySelector('[data-test=new-project-panel]')).not.toBeNull()
    expect(document.querySelector('[data-test=project-modal]')).toBeNull()
    document.querySelector<HTMLButtonElement>('[data-test=np-continue]')!.click()
    await flushPromises()
    expect(document.querySelector('[data-test=new-project-panel]')).toBeNull()
    expect(document.querySelector('[data-test=project-modal]')).not.toBeNull()
    w.unmount()
    vi.unstubAllGlobals()
  })
})

describe('duplicar projeto', () => {
  it('cria a cópia, avisa e recarrega a lista', async () => {
    const d = deps()
    const s = useProjects(d)
    await s.saveProject(null, input('Portal'))
    await s.load()
    expect(await s.duplicateProject(s.result.value.items[0], '  Portal 2  ', 14)).toBe(true)
    expect(d.repo.lastDuplicate).toEqual({ id: '1', name: 'Portal 2', shiftDays: 14 })
    expect(s.result.value.items.map((p) => p.name)).toEqual(['Portal', 'Portal 2'])
    expect(s.notice.value).toContain('duplicado')
  })

  it('usa o nome padrão do servidor quando o nome vem vazio e recusa deslocamento inválido', async () => {
    const d = deps()
    const s = useProjects(d)
    await s.saveProject(null, input('Portal'))
    await s.load()
    await s.duplicateProject(s.result.value.items[0], '   ', 0)
    expect(d.repo.lastDuplicate?.name).toBeNull()
    expect(await s.duplicateProject(s.result.value.items[0], null, 1.5)).toBe(false)
    expect(await s.duplicateProject(s.result.value.items[0], null, 99999)).toBe(false)
    expect(s.error.value).toContain('entre -3650 e 3650')
    expect(d.repo.calls.filter((c) => c === 'duplicate')).toHaveLength(1)
  })
})

describe('DuplicateDialog', () => {
  const mountDialog = (props: Record<string, unknown> = {}) =>
    mount(DuplicateDialog, { props: { open: true, title: 'Duplicar', description: 'desc', ...props }, attachTo: document.body })

  it('sem deslocamento envia 0 e só mostra o nome quando pedido', async () => {
    const w = mountDialog()
    expect(document.querySelector('[data-test=duplicate-name]')).toBeNull()
    ;(document.querySelector('[data-test=duplicate-ok]') as HTMLButtonElement).click()
    expect(w.emitted('confirm')![0]).toEqual([{ name: null, shiftDays: 0 }])
    w.unmount()
  })

  it('com deslocamento envia os dias informados (inclusive negativos) e o nome editado', async () => {
    const w = mountDialog({ defaultName: 'Portal (cópia)' })
    const name = document.querySelector('[data-test=duplicate-name]') as HTMLInputElement
    name.value = 'Portal v2'
    name.dispatchEvent(new Event('input'))
    const check = document.querySelector('[data-test=duplicate-shift]') as HTMLInputElement
    check.click()
    await flushPromises()
    const days = document.querySelector('[data-test=duplicate-days]') as HTMLInputElement
    days.value = '-3'
    days.dispatchEvent(new Event('input'))
    ;(document.querySelector('[data-test=duplicate-ok]') as HTMLButtonElement).click()
    expect(w.emitted('confirm')![0]).toEqual([{ name: 'Portal v2', shiftDays: -3 }])
    w.unmount()
  })
})
