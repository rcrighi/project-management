import { describe, expect, it } from 'vitest'
import type { Project, ProjectGroup } from '@/domain/projects/Project'
import { buildGroupTree, groupOptions, projectsToCsv, repositoryProvider, validateGroupName, validateProject, validateRepositories } from '@/domain/projects/ProjectRules'

const input = { name: ' ERP ', type: 'Web' as const, version: ' 1.0 ', status: 'Planned' as const, groupId: null, plannedValue: 0, returnValue: 0 }

describe('validateProject', () => {
  it('apara nome e versão', () => {
    expect(validateProject(input)).toMatchObject({ name: 'ERP', version: '1.0' })
  })
  it('aceita valor planejado e de retorno, arredondando em centavos, e rejeita negativos', () => {
    expect(validateProject({ ...input, plannedValue: 1000.456, returnValue: 5000 })).toMatchObject({ plannedValue: 1000.46, returnValue: 5000 })
    expect(() => validateProject({ ...input, plannedValue: -1 })).toThrow('valor planejado')
    expect(() => validateProject({ ...input, returnValue: -5 })).toThrow('valor de retorno')
  })
  it('exige nome e limita tamanhos', () => {
    expect(() => validateProject({ ...input, name: ' ' })).toThrow('O nome do projeto é obrigatório.')
    expect(() => validateProject({ ...input, name: 'x'.repeat(201) })).toThrow('no máximo 200')
    expect(() => validateProject({ ...input, version: '1'.repeat(51) })).toThrow('no máximo 50')
  })
})

describe('validateGroupName', () => {
  it('exige e apara', () => {
    expect(validateGroupName(' Core ')).toBe('Core')
    expect(() => validateGroupName('  ')).toThrow('O nome do grupo é obrigatório.')
    expect(() => validateGroupName('x'.repeat(101))).toThrow('no máximo 100')
  })
})

const groups: ProjectGroup[] = [
  { id: 'c', name: 'Zeta', parentId: 'a' },
  { id: 'a', name: 'Plataforma', parentId: null },
  { id: 'b', name: 'Alfa', parentId: null },
  { id: 'd', name: 'Beta', parentId: 'a' },
]

describe('buildGroupTree', () => {
  it('monta a árvore ordenada por nome', () => {
    const tree = buildGroupTree(groups)
    expect(tree.map((n) => n.name)).toEqual(['Alfa', 'Plataforma'])
    expect(tree[1].children.map((n) => n.name)).toEqual(['Beta', 'Zeta'])
  })
  it('trata pai inexistente como raiz', () => {
    expect(buildGroupTree([{ id: 'x', name: 'Órfão', parentId: 'nope' }])).toHaveLength(1)
  })
})

describe('groupOptions', () => {
  it('mostra o caminho completo', () => {
    expect(groupOptions(groups).map((o) => o.label)).toEqual(['Alfa', 'Plataforma', 'Plataforma / Beta', 'Plataforma / Zeta'])
  })
})

describe('projectsToCsv', () => {
  it('gera CSV com separador ; e escapa aspas e quebras', () => {
    const p: Project = { id: '1', name: 'A "B"; C', type: 'Api', version: '', status: 'Completed', groupId: null, groupName: null, createdAt: '' }
    expect(projectsToCsv([p])).toBe('#;Nome;Grupo;Tipo;Versão;Situação\r\n1;"A ""B""; C";;API;;Concluído')
  })
})

describe('repositórios do projeto', () => {
  const repo = (url: string, name = '', branch = '') => ({ url, name, branch })

  it('aceita http(s), ssh e formato scp, e apara os campos', () => {
    const [a, b, c] = validateRepositories([repo(' https://github.com/acme/portal.git ', '', ' main '), repo('git@gitlab.com:acme/api.git'), repo('ssh://git@git.local/x/y', 'Y')])
    expect(a).toEqual({ name: 'portal', url: 'https://github.com/acme/portal.git', branch: 'main' })
    expect(b.name).toBe('api')
    expect(c.name).toBe('Y')
  })
  it('detecta o provedor pelo endereço', () => {
    expect(repositoryProvider('https://github.com/a/b')).toBe('GitHub')
    expect(repositoryProvider('git@gitlab.com:a/b.git')).toBe('GitLab')
    expect(repositoryProvider('https://bitbucket.org/a/b')).toBe('Bitbucket')
    expect(repositoryProvider('https://dev.azure.com/a/p/_git/b')).toBe('AzureDevOps')
    expect(repositoryProvider('ssh://git@git.local/b')).toBe('Other')
  })
  it('rejeita endereço vazio, inválido e repetido, mas não limita a quantidade', () => {
    expect(() => validateRepositories([repo(' ')])).toThrow('obrigatório')
    expect(() => validateRepositories([repo('portal')])).toThrow('inválido')
    expect(() => validateRepositories([repo('ftp://host/x')])).toThrow('inválido')
    expect(() => validateRepositories([repo('https://github.com/a/b.git'), repo('https://github.com/A/B/')])).toThrow('mais de uma vez')
    expect(validateRepositories(Array.from({ length: 150 }, (_, i) => repo(`https://github.com/a/r${i}`)))).toHaveLength(150)
  })
  it('validateProject valida os repositórios e mantém ausente quando não informados', () => {
    expect(validateProject(input).repositories).toBeUndefined()
    expect(validateProject({ ...input, repositories: [repo('https://github.com/a/b')] }).repositories).toHaveLength(1)
    expect(() => validateProject({ ...input, repositories: [repo('x')] })).toThrow('inválido')
  })
})
