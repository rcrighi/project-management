import { mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'
import type { Project, ProjectInput } from '@/domain/projects/Project'
import ProjectModal from '@/presentation/components/ProjectModal.vue'

const q = (sel: string) => document.querySelector<HTMLElement>(`[data-test=${sel}]`)!
const type = async (w: VueWrapper, sel: string, value: string) => {
  const el = q(sel) as HTMLInputElement
  el.value = value
  el.dispatchEvent(new Event('input'))
  await w.vm.$nextTick()
}
const click = async (w: VueWrapper, sel: string) => { q(sel).click(); await w.vm.$nextTick() }

const project: Project = {
  id: 'p1', name: 'Portal', type: 'Web', version: '1.0', status: 'Planned', groupId: null, groupName: null, createdAt: '2026-01-01',
  plannedValue: 0, returnValue: 0, repositories: [{ name: 'portal', url: 'https://github.com/acme/portal.git', branch: 'main' }],
}

describe('ProjectModal — repositórios', () => {
  const mounted: VueWrapper[] = []
  afterEach(() => { mounted.splice(0).forEach((w) => w.unmount()); document.body.innerHTML = '' })
  const mountIt = async (p: Project | null) => {
    const w = mount(ProjectModal, { props: { open: false, project: p, groups: [], defaultGroupId: null }, attachTo: document.body })
    mounted.push(w)
    await w.setProps({ open: true })
    return w
  }
  const saved = (w: VueWrapper) => w.emitted('save')![0][0] as ProjectInput

  it('mostra os repositórios do projeto e permite remover', async () => {
    const w = await mountIt(project)
    expect(document.querySelectorAll('[data-test=repos-list] li')).toHaveLength(1)
    expect(q('repo-provider').textContent).toBe('GitHub')

    await click(w, 'repo-remove')
    expect(q('repos-empty')).not.toBeNull()
    await click(w, 'project-save')
    expect(saved(w).repositories).toEqual([])
  })

  it('adiciona um repositório novo e o envia ao salvar', async () => {
    const w = await mountIt(null)
    await w.vm.$nextTick()
    await type(w, 'project-name', 'Novo')
    await type(w, 'repo-url', 'git@gitlab.com:acme/api.git')
    await type(w, 'repo-branch', 'develop')
    await click(w, 'repo-add')

    expect((q('repo-url') as HTMLInputElement).value).toBe('')
    expect(q('repo-provider').textContent).toBe('GitLab')
    await click(w, 'project-save')
    expect(saved(w).repositories).toEqual([{ name: 'api', url: 'git@gitlab.com:acme/api.git', branch: 'develop' }])
  })

  it('endereço inválido ou repetido mostra o erro e não adiciona', async () => {
    const w = await mountIt(project)
    await w.vm.$nextTick()
    await type(w, 'repo-url', 'portal')
    await click(w, 'repo-add')
    expect(q('repo-error').textContent).toContain('inválido')

    await type(w, 'repo-url', 'https://github.com/acme/portal')
    await click(w, 'repo-add')
    expect(q('repo-error').textContent).toContain('mais de uma vez')
    expect(document.querySelectorAll('[data-test=repos-list] li')).toHaveLength(1)
  })

  it('o endereço digitado e não adicionado é incluído ao salvar; se inválido, bloqueia o salvamento', async () => {
    const w = await mountIt(null)
    await w.vm.$nextTick()
    await type(w, 'project-name', 'Novo')
    await type(w, 'repo-url', 'quebrado')
    await click(w, 'project-save')
    expect(w.emitted('save')).toBeUndefined()
    expect(q('repo-error')).not.toBeNull()

    await type(w, 'repo-url', 'https://github.com/acme/x')
    await click(w, 'project-save')
    expect(saved(w).repositories).toHaveLength(1)
  })
})
