import { describe, expect, it } from 'vitest'
import { Customer } from '@/domain/customers/Customer'
import { Email } from '@/domain/customers/Email'
import { DomainError } from '@/domain/shared/DomainError'

describe('Email', () => {
  it('normaliza para minúsculas e remove espaços', () => {
    expect(Email.create('  Ana@X.com ').value).toBe('ana@x.com')
  })
  it.each(['', 'abc', '@x.com', 'a@'])('rejeita "%s"', (v) => {
    expect(() => Email.create(v)).toThrow(DomainError)
  })
  it('compara por valor', () => {
    expect(Email.create('a@b.c').equals(Email.create('A@B.C'))).toBe(true)
  })
})

describe('Customer', () => {
  const base = { id: '1', email: 'a@b.c', createdAt: new Date() }
  it('cria cliente válido com nome aparado', () => {
    expect(Customer.create({ ...base, name: ' Ana ' }).name).toBe('Ana')
  })
  it('exige nome', () => {
    expect(() => Customer.create({ ...base, name: '  ' })).toThrow('O nome é obrigatório.')
  })
  it('exige e-mail válido', () => {
    expect(() => Customer.create({ ...base, name: 'Ana', email: 'x' })).toThrow('E-mail inválido.')
  })
})
