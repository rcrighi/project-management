import { describe, expect, it, vi } from 'vitest'
import { HttpProjectRepository } from '@/infrastructure/projects/HttpProjectRepository'

describe('HttpProjectRepository', () => {
  it('monta a consulta de listagem com busca e grupo', async () => {
    const http = { request: vi.fn().mockResolvedValue({ items: [], total: 0, page: 1, pageSize: 10 }) }
    const repo = new HttpProjectRepository(http)
    await repo.list({ search: 'erp x', groupId: 'g1', page: 2, pageSize: 25 })
    await repo.list({ search: '', groupId: null, page: 1, pageSize: 10 })
    expect(http.request.mock.calls[0]).toEqual(['GET', '/api/projects?page=2&pageSize=25&search=erp+x&groupId=g1'])
    expect(http.request.mock.calls[1]).toEqual(['GET', '/api/projects?page=1&pageSize=10'])
  })

  it('usa os verbos e rotas corretos', async () => {
    const http = { request: vi.fn().mockResolvedValue({}) }
    const repo = new HttpProjectRepository(http)
    const input = { name: 'A', type: 'Web' as const, version: '', status: 'Planned' as const, groupId: null }
    await repo.create(input)
    await repo.update('1', input)
    await repo.move('1', 'g')
    await repo.remove('1')
    await repo.listGroups()
    await repo.createGroup('G', null)
    expect(http.request.mock.calls.map((c) => [c[0], c[1]])).toEqual([
      ['POST', '/api/projects'], ['PUT', '/api/projects/1'], ['PUT', '/api/projects/1/group'],
      ['DELETE', '/api/projects/1'], ['GET', '/api/project-groups'], ['POST', '/api/project-groups'],
    ])
    expect(http.request.mock.calls[2][2]).toEqual({ groupId: 'g' })
  })
})
