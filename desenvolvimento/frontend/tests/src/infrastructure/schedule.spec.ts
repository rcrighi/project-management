import { describe, expect, it, vi } from 'vitest'
import { HttpScheduleRepository } from '@/infrastructure/schedules/HttpScheduleRepository'

describe('HttpScheduleRepository', () => {
  it('usa os verbos e rotas corretos', async () => {
    const http = { request: vi.fn().mockResolvedValue({}) }
    const repo = new HttpScheduleRepository(http)
    const update = { name: 'A', durationDays: 1, start: '2026-10-19', percentComplete: 0, resourceNames: '', notes: '', predecessors: [] }
    await repo.get('p')
    await repo.addTask('p', { durationDays: 2, afterTaskId: 't' })
    await repo.updateTask('p', 't', update)
    await repo.deleteTask('p', 't')
    await repo.indent('p', 't')
    await repo.outdent('p', 't')
    await repo.move('p', 't', 'Down')
    await repo.saveBaseline('p')
    await repo.clearBaseline('p')
    expect(http.request.mock.calls.map((c) => [c[0], c[1]])).toEqual([
      ['GET', '/api/projects/p/schedule'],
      ['POST', '/api/projects/p/schedule/tasks'],
      ['PUT', '/api/projects/p/schedule/tasks/t'],
      ['DELETE', '/api/projects/p/schedule/tasks/t'],
      ['POST', '/api/projects/p/schedule/tasks/t/indent'],
      ['POST', '/api/projects/p/schedule/tasks/t/outdent'],
      ['POST', '/api/projects/p/schedule/tasks/t/move'],
      ['POST', '/api/projects/p/schedule/baseline'],
      ['DELETE', '/api/projects/p/schedule/baseline'],
    ])
    expect(http.request.mock.calls[6][2]).toEqual({ direction: 'Down' })
  })
})
