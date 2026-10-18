import type { Customer } from './Customer'

export interface CustomerData {
  name: string
  email: string
}

export interface CustomerRepository {
  list(): Promise<Customer[]>
  get(id: string): Promise<Customer>
  create(data: CustomerData): Promise<Customer>
  update(id: string, data: CustomerData): Promise<Customer>
  remove(id: string): Promise<void>
}
