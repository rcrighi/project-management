import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'
import { CreateProjectFromTemplate, DeleteTemplate, ListTemplates, SaveProjectAsTemplate } from '@/application/templates/TemplateUseCases'
import type { Project, ProjectInput } from '@/domain/projects/Project'
import type { CreateFromTemplateInput, ProjectTemplate, SaveTemplateInput } from '@/domain/templates/Template'
import type { TemplateRepository } from '@/domain/templates/TemplateRepository'
import { filterTemplates, templateContents } from '@/domain/templates/TemplateRules'
import NewProjectPanel from '@/presentation/components/NewProjectPanel.vue'
import ProjectModal from '@/presentation/components/ProjectModal.vue'
import SaveTemplateDialog from '@/presentation/components/SaveTemplateDialog.vue'
import { useTemplates } from '@/presentation/composables/useTemplates'

const tpl = (over: Partial<ProjectTemplate> = {}): ProjectTemplate => ({
  id: 't1', name: 'Sistema web padrão', description: 'Fluxo completo', type: 'Api', version: '1.0', plannedValue: 5000, returnValue: 9000,
  sourceProjectName: 'Portal', createdBy: 'admin', createdAt: '2026-10-18T12:00:00Z', taskCount: 12, columnCount: 4, resourceCount: 2, expenseCount: 1, ...over,
})

const save = (over: Partial<SaveTemplateInput> = {}): SaveTemplateInput => ({ name: 'Modelo', description: '', includeSchedule: true, includeBoard: true, includeExpenses: true, ...over })
const projectInput: ProjectInput = { name: 'Novo', type: 'Web', version: '1', status: 'Planned', groupId: null, plannedValue: 0, returnValue: 0 }

class FakeRepo implements TemplateRepository {
  items: ProjectTemplate[] = [tpl()]
  calls: string[] = []
  last?: { id: string; input: CreateFromTemplateInput }
  async list() { return this.items }
  async saveFromProject(projectId: string, input: SaveTemplateInput) {
    this.calls.push(`save:${projectId}`)
    if (this.items.some((t) => t.name === input.name)) throw new Error('Já existe um modelo com este nome.')
    const t = tpl({ id: `t${this.items.length + 1}`, name: input.name }); this.items.push(t); return t
  }
  async remove(id: string) { this.calls.push('remove'); this.items = this.items.filter((t) => t.id !== id) }
  async createProject(id: string, input: CreateFromTemplateInput) { this.last = { id, input }; return { ...input.project, id: 'p1', groupName: null, createdAt: '' } as Project }
}

const deps = (repo = new FakeRepo()) => ({
  repo,
  listTemplates: new ListTemplates(repo),
  saveProjectAsTemplate: new SaveProjectAsTemplate(repo),
  deleteTemplate: new DeleteTemplate(repo),
  createProjectFromTemplate: new CreateProjectFromTemplate(repo),
})

describe('regras de modelos', () => {
  it('resume o conteúdo e filtra por nome ou descrição', () => {
    expect(templateContents(tpl()).map((c) => c.label)).toEqual(['12 tarefas', '4 colunas', '1 despesa'])
    expect(templateContents(tpl({ taskCount: 1, columnCount: 0, expenseCount: 0 })).map((c) => c.label)).toEqual(['1 tarefa'])
    const list = [tpl(), tpl({ id: 't2', name: 'Mobile', description: 'App' })]
    expect(filterTemplates(list, ' mobile ').map((t) => t.id)).toEqual(['t2'])
    expect(filterTemplates(list, 'fluxo').map((t) => t.id)).toEqual(['t1'])
    expect(filterTemplates(list, '')).toHaveLength(2)
  })
})

describe('useTemplates', () => {
  it('lista, salva, cria projeto e exclui', async () => {
    const d = deps()
    const s = useTemplates(d)
    await s.load()
    expect(s.templates.value).toHaveLength(1)

    expect(await s.saveFromProject({ id: 'p9' } as Project, save({ name: '  Novo modelo ' }))).toBe(true)
    expect(d.repo.calls).toContain('save:p9')
    expect(d.repo.items.at(-1)?.name).toBe('Novo modelo')

    const created = await s.createProject(s.templates.value[0], { project: projectInput, startDate: '2026-11-02' })
    expect(created?.name).toBe('Novo')
    expect(d.repo.last).toMatchObject({ id: 't1', input: { startDate: '2026-11-02' } })

    expect(await s.remove(s.templates.value[0])).toBe(true)
    expect(s.templates.value.map((t) => t.id)).toEqual(['t2'])
  })

  it('valida antes de enviar e expõe o erro da API', async () => {
    const d = deps()
    const s = useTemplates(d)
    expect(await s.saveFromProject({ id: 'p' } as Project, save({ name: ' ' }))).toBe(false)
    expect(s.error.value).toBe('O nome do modelo é obrigatório.')
    expect(await s.saveFromProject({ id: 'p' } as Project, save({ includeSchedule: false, includeBoard: false, includeExpenses: false }))).toBe(false)
    expect(s.error.value).toContain('ao menos um item')
    expect(d.repo.calls).toEqual([])

    expect(await s.saveFromProject({ id: 'p' } as Project, save({ name: 'Sistema web padrão' }))).toBe(false)
    expect(s.error.value).toBe('Já existe um modelo com este nome.')

    expect(await s.createProject(tpl(), { project: { ...projectInput, name: ' ' }, startDate: '2026-11-02' })).toBeNull()
    expect(await s.createProject(tpl(), { project: projectInput, startDate: '' })).toBeNull()
    expect(s.error.value).toBe('Informe a data de início do projeto.')
    expect(d.repo.last).toBeUndefined()
  })
})

// Os diálogos usam Teleport: o DOM fica em document.body.
const q = (sel: string) => document.querySelector<HTMLElement>(`[data-test=${sel}]`)
const qa = (sel: string) => [...document.querySelectorAll<HTMLElement>(`[data-test=${sel}]`)]
const click = async (el: HTMLElement | null) => { el!.click(); await flushPromises() }
const type = async (el: HTMLElement | null, value: string) => {
  const input = el as HTMLInputElement
  input.value = value
  input.dispatchEvent(new Event('input'))
  await flushPromises()
}
const toggle = async (el: HTMLElement | null, checked: boolean) => {
  const input = el as HTMLInputElement
  input.checked = checked
  input.dispatchEvent(new Event('change'))
  await flushPromises()
}

const mounted: VueWrapper[] = []
afterEach(() => { mounted.splice(0).forEach((w) => w.unmount()); document.body.innerHTML = '' })
const track = <T extends VueWrapper>(w: T) => { mounted.push(w); return w }

describe('NewProjectPanel', () => {
  const mountPanel = (props: Record<string, unknown> = {}) =>
    track(mount(NewProjectPanel, { props: { open: true, templates: [tpl(), tpl({ id: 't2', name: 'Mobile' })], ...props }, attachTo: document.body }))

  it('começa em branco e continua sem modelo', async () => {
    const w = mountPanel()
    expect(q('np-choice')!.textContent).toBe('Projeto em branco')
    await click(q('np-continue'))
    expect(w.emitted('choose')?.[0]).toEqual([null])
  })

  it('escolhe um modelo, pode voltar para o branco e exclui sem escolher', async () => {
    const w = mountPanel()
    expect(qa('np-template')).toHaveLength(2)
    await click(qa('np-pick')[1])
    expect(q('np-choice')!.textContent).toBe('Modelo: Mobile')
    await click(q('np-continue'))
    expect((w.emitted('choose')?.[0]?.[0] as ProjectTemplate).id).toBe('t2')

    await click(q('np-blank'))
    expect(q('np-choice')!.textContent).toBe('Projeto em branco')

    await click(qa('np-delete')[0])
    expect((w.emitted('delete')?.[0]?.[0] as ProjectTemplate).id).toBe('t1')
    expect(w.emitted('choose')).toHaveLength(1)
  })

  it('mostra estado vazio e fecha pelo X', async () => {
    const w = mountPanel({ templates: [] })
    expect(q('np-empty')).not.toBeNull()
    await click(q('np-close'))
    expect(w.emitted('close')).toHaveLength(1)
  })

  it('só oferece busca com vários modelos', async () => {
    mountPanel()
    expect(q('np-search')).toBeNull()
    document.body.innerHTML = ''
    const many = Array.from({ length: 5 }, (_, i) => tpl({ id: `x${i}`, name: i === 3 ? 'Especial' : `Modelo ${i}` }))
    mountPanel({ templates: many })
    await type(q('np-search'), 'especial')
    expect(qa('np-template')).toHaveLength(1)
    await type(q('np-search'), 'zzz')
    expect(q('np-no-match')).not.toBeNull()
  })
})

describe('SaveTemplateDialog', () => {
  it('sugere o nome do projeto e envia as opções marcadas', async () => {
    const w = track(mount(SaveTemplateDialog, { props: { open: false, projectName: 'Portal' }, attachTo: document.body }))
    await w.setProps({ open: true })
    expect((q('template-name') as HTMLInputElement).value).toBe('Portal')
    await toggle(q('template-includeBoard'), false)
    await type(q('template-description'), 'Para portais')
    q('save-template-dialog')!.querySelector('form')!.dispatchEvent(new Event('submit'))
    await flushPromises()
    expect(w.emitted('confirm')?.[0]).toEqual([{ name: 'Portal', description: 'Para portais', includeSchedule: true, includeBoard: false, includeExpenses: true }])
  })
})

describe('ProjectModal a partir de modelo', () => {
  const mountModal = async (template?: ProjectTemplate) => {
    const w = track(mount(ProjectModal, { props: { open: false, project: null, template, groups: [], defaultGroupId: null }, attachTo: document.body }))
    await w.setProps({ open: true })
    return w
  }

  it('pré-preenche o cadastro, pede o início e envia a data junto', async () => {
    const w = await mountModal(tpl())
    expect(q('project-template-info')!.textContent).toContain('12 tarefas')
    expect(q('type-Api')!.getAttribute('aria-checked')).toBe('true')
    await click(q('type-Mobile'))
    await click(q('type-Api'))
    await click(q('status-InProgress'))
    expect((q('project-version') as HTMLInputElement).value).toBe('1.0')
    expect((q('project-name') as HTMLInputElement).value).toBe('')

    await type(q('project-name'), 'Meu projeto')
    await type(q('project-start-date'), '2026-12-01')
    await click(q('project-save'))
    const [input, start] = w.emitted('save')![0] as [ProjectInput, string]
    expect(input).toMatchObject({ name: 'Meu projeto', type: 'Api', status: 'InProgress', plannedValue: 5000, returnValue: 9000 })
    expect(start).toBe('2026-12-01')
    expect(q('project-roi')!.textContent).toContain('80%')
  })

  it('projeto em branco não pede início nem envia data', async () => {
    const w = await mountModal()
    expect(q('project-template-info')).toBeNull()
    await type(q('project-name'), 'X')
    await click(q('project-save'))
    expect(w.emitted('save')![0][1]).toBeUndefined()
  })
})
