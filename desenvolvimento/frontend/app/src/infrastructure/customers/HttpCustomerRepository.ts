import { Customer } from '@/domain/customers/Customer'
import type { CustomerData, CustomerRepository } from '@/domain/customers/CustomerRepository'
import type { HttpClient } from '../http/HttpClient'

interface CustomerDto {
  id: string
  name: string
  email: string
  createdAt: string
}

const toDomain = (dto: CustomerDto): Customer =>
  Customer.create({ id: dto.id, name: dto.name, email: dto.email, createdAt: new Date(dto.createdAt) })

export class HttpCustomerRepository implements CustomerRepository {
  private readonly resource = '/api/customers'

  constructor(private readonly http: HttpClient) {}

  async list(): Promise<Customer[]> {
    return (await this.http.request<CustomerDto[]>('GET', this.resource)).map(toDomain)
  }

  async get(id: string): Promise<Customer> {
    return toDomain(await this.http.request<CustomerDto>('GET', `${this.resource}/${id}`))
  }

  async create(data: CustomerData): Promise<Customer> {
    return toDomain(await this.http.request<CustomerDto>('POST', this.resource, data))
  }

  async update(id: string, data: CustomerData): Promise<Customer> {
    return toDomain(await this.http.request<CustomerDto>('PUT', `${this.resource}/${id}`, data))
  }

  async remove(id: string): Promise<void> {
    await this.http.request<void>('DELETE', `${this.resource}/${id}`)
  }
}
