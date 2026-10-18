import { describe, expect, it } from 'vitest'
import { DomainError } from '@/domain/shared/DomainError'
import {
  TASK_UPDATE_LIMITS, workdaysLabel, daysLabel, isDirty, normalizeCategories, notificationState, toInput, validateProjectNotificationSettings,
  type ProjectNotificationSettings, type ProjectNotificationSettingsInput,
} from '@/domain/projectNotifications/ProjectNotificationSettings'
import { ALL_CATEGORIES } from '@/domain/projectNotifications/ProjectNotifications'

const input = (over: Partial<ProjectNotificationSettingsInput> = {}): ProjectNotificationSettingsInput => ({
  emailEnabled: true, categories: [...ALL_CATEGORIES], dueSoonDays: null, staleDays: null, taskUpdateDays: null, ...over,
})

describe('validateProjectNotificationSettings', () => {
  it('aceita o padrão e os limites das faixas', () => {
    expect(validateProjectNotificationSettings(input())).toEqual(input())
    expect(validateProjectNotificationSettings(input({ dueSoonDays: 0, staleDays: 1 }))).toMatchObject({ dueSoonDays: 0, staleDays: 1 })
    expect(validateProjectNotificationSettings(input({ dueSoonDays: 30, staleDays: 365 }))).toMatchObject({ dueSoonDays: 30, staleDays: 365 })
  })

  it('recusa valores fora da faixa ou não inteiros, antes de chamar a API', () => {
    expect(() => validateProjectNotificationSettings(input({ dueSoonDays: -1 }))).toThrow(DomainError)
    expect(() => validateProjectNotificationSettings(input({ dueSoonDays: 31 }))).toThrow('antecedência')
    expect(() => validateProjectNotificationSettings(input({ staleDays: 0 }))).toThrow('sem atualização')
    expect(() => validateProjectNotificationSettings(input({ staleDays: 366 }))).toThrow('entre 1 e 365')
    expect(() => validateProjectNotificationSettings(input({ dueSoonDays: 2.5 }))).toThrow('inteiro')
  })

  it('ordena e deduplica as categorias', () => {
    expect(normalizeCategories(['Financial', 'Tasks', 'Tasks', 'Schedule'])).toEqual(ALL_CATEGORIES.filter((c) => ['Financial', 'Tasks', 'Schedule'].includes(c)))
    expect(validateProjectNotificationSettings(input({ categories: ['Financial', 'Financial'] })).categories).toEqual(['Financial'])
  })
})

describe('isDirty / toInput', () => {
  const saved: ProjectNotificationSettings = {
    projectId: 'p', projectName: 'Portal', emailEnabled: true, categories: ['Tasks', 'Schedule'], dueSoonDays: 5, staleDays: null, taskUpdateDays: null,
    defaultDueSoonDays: 3, defaultStaleDays: 7, defaultTaskUpdateDays: 1, lastTaskUpdateReminderOn: null, isDefault: false, updatedAt: null,
  }

  it('toInput copia só o que se edita, sem compartilhar a lista', () => {
    const i = toInput(saved)
    expect(i).toEqual({ emailEnabled: true, categories: ['Tasks', 'Schedule'], dueSoonDays: 5, staleDays: null, taskUpdateDays: null })
    i.categories.push('Financial')
    expect(saved.categories).toEqual(['Tasks', 'Schedule'])
  })

  it('só há alteração quando algo mudou (a ordem das categorias não conta)', () => {
    const base = toInput(saved)
    expect(isDirty(base, { ...base, categories: ['Schedule', 'Tasks'] })).toBe(false)
    expect(isDirty(base, { ...base, emailEnabled: false })).toBe(true)
    expect(isDirty(base, { ...base, dueSoonDays: null })).toBe(true)
    expect(isDirty(base, { ...base, staleDays: 14 })).toBe(true)
    expect(isDirty(base, { ...base, categories: ['Tasks'] })).toBe(true)
    expect(isDirty(base, { ...base, taskUpdateDays: 2 })).toBe(true)
  })
})

describe('notificationState / daysLabel', () => {
  it('resume o que o projeto notifica', () => {
    expect(notificationState(input())).toBe('all')
    expect(notificationState(input({ categories: ['Tasks'] }))).toBe('partial')
    expect(notificationState(input({ emailEnabled: false }))).toBe('off')
    expect(notificationState(input({ categories: [] }))).toBe('off')
  })
  it('escreve os dias', () => {
    expect([0, 1, 3].map(daysLabel)).toEqual(['no próprio dia', '1 dia', '3 dias'])
  })
})

describe('acompanhamento de atividades (Tarefa sem atualização)', () => {
  it('desligado por padrão (nulo) e aceita 1 a 30 dias úteis', () => {
    expect(validateProjectNotificationSettings(input()).taskUpdateDays).toBeNull()
    expect(validateProjectNotificationSettings(input({ taskUpdateDays: TASK_UPDATE_LIMITS.min })).taskUpdateDays).toBe(1)
    expect(validateProjectNotificationSettings(input({ taskUpdateDays: TASK_UPDATE_LIMITS.max })).taskUpdateDays).toBe(30)
  })

  it('recusa valores fora da faixa ou não inteiros, antes de chamar a API', () => {
    for (const bad of [0, 31, -2, 1.5]) expect(() => validateProjectNotificationSettings(input({ taskUpdateDays: bad }))).toThrow(DomainError)
    expect(() => validateProjectNotificationSettings(input({ taskUpdateDays: 0 }))).toThrow('entre 1 e 30')
  })

  it('escreve os dias úteis', () => {
    expect([1, 2, 5].map(workdaysLabel)).toEqual(['1 dia útil', '2 dias úteis', '5 dias úteis'])
  })
})
