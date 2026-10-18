import { describe, expect, it } from 'vitest'
import { ALL_CATEGORIES, CATEGORIES, GROUP_TEMPLATES, coverage, initials, parseRecipients, validateGroup, type NotificationGroup, type NotificationGroupInput } from '@/domain/projectNotifications/ProjectNotifications'
import { DomainError } from '@/domain/shared/DomainError'

const input = (over: Partial<NotificationGroupInput> = {}): NotificationGroupInput => ({
  name: ' Diretoria ', description: ' Aprova mudanças ', active: true, categories: ['Financial', 'Schedule', 'Financial'], members: [{ name: ' Ana ', email: ' ANA@Empresa.com ' }], ...over,
})
const group = (id: string, over: Partial<NotificationGroup> = {}): NotificationGroup => ({ id, name: id, description: '', active: true, categories: ['Tasks'], members: [{ name: '', email: `${id}@x.com` }], createdAt: '', ...over })

describe('validateGroup', () => {
  it('apara textos, normaliza e-mails e ordena/deduplica os tipos', () => {
    expect(validateGroup(input())).toEqual({
      name: 'Diretoria', description: 'Aprova mudanças', active: true, categories: ['Schedule', 'Financial'], members: [{ name: 'Ana', email: 'ana@empresa.com' }],
    })
  })
  it.each([
    [{ name: ' ' }, 'O nome do grupo é obrigatório.'],
    [{ categories: [] }, 'Escolha ao menos um tipo de notificação'],
    [{ members: [{ name: '', email: 'sem-arroba' }] }, 'E-mail inválido'],
    [{ name: 'x'.repeat(81) }, 'no máximo 80'],
    [{ description: 'x'.repeat(201) }, 'no máximo 200'],
    [{ members: Array.from({ length: 51 }, (_, i) => ({ name: '', email: `p${i}@x.com` })) }, 'no máximo 50'],
  ])('rejeita %j', (over, msg) => {
    expect(() => validateGroup(input(over))).toThrow(DomainError)
    expect(() => validateGroup(input(over))).toThrow(msg)
  })
  it('um grupo sem signatários é válido (em preparação)', () => {
    expect(() => validateGroup(input({ members: [] }))).not.toThrow()
  })
})

describe('parseRecipients', () => {
  it('lê e-mails separados por vírgula, ponto e vírgula ou linha, e o formato "Nome <e-mail>"', () => {
    const { added, invalid } = parseRecipients('ana@x.com, Bia Souza <BIA@y.com>;\ncarlos@z.com\n  ')
    expect(added).toEqual([{ name: '', email: 'ana@x.com' }, { name: 'Bia Souza', email: 'bia@y.com' }, { name: '', email: 'carlos@z.com' }])
    expect(invalid).toEqual([])
  })
  it('ignora repetidos (inclusive os já existentes) e separa os inválidos', () => {
    const { added, invalid } = parseRecipients('ana@x.com, ANA@x.com, novo@x.com, lixo, @sem.com', [{ name: 'Ana', email: 'ana@x.com' }])
    expect(added.map((a) => a.email)).toEqual(['novo@x.com'])
    expect(invalid).toEqual(['lixo', '@sem.com'])
  })
})

describe('catálogo, cobertura e modelos', () => {
  it('há 7 tipos, com cor, ícone e exemplo', () => {
    expect(ALL_CATEGORIES).toHaveLength(7)
    for (const c of CATEGORIES) { expect(c.color).toMatch(/^#/); expect(c.icon.length).toBeGreaterThan(0); expect(c.example.length).toBeGreaterThan(5) }
    expect(ALL_CATEGORIES).toEqual(expect.arrayContaining(['Project', 'Schedule', 'Tasks', 'Impacts', 'Comments', 'Resources', 'Financial']))
  })
  it('cobertura conta só grupos ativos e com signatários', () => {
    const c = coverage([
      group('a', { categories: ['Tasks', 'Schedule'] }),
      group('b', { categories: ['Tasks'], active: false }),
      group('c', { categories: ['Financial'], members: [] }),
      group('d', { categories: ['Tasks'] }),
    ])
    expect(c.Tasks).toBe(2)
    expect(c.Schedule).toBe(1)
    expect(c.Financial).toBe(0)
  })
  it('modelos usam tipos válidos e o de gestão recebe tudo', () => {
    for (const t of GROUP_TEMPLATES) for (const cat of t.categories) expect(ALL_CATEGORIES).toContain(cat)
    expect(GROUP_TEMPLATES.find((t) => t.id === 'management')!.categories).toHaveLength(7)
  })
  it('iniciais', () => {
    expect(initials('Ana Souza')).toBe('AS')
    expect(initials('ana.souza@x.com')).toBe('AS')
    expect(initials('')).toBe('?')
  })
})
