<script setup lang="ts">
import { useI18n } from '../i18n'
import { onMounted, ref } from 'vue'
import type { Customer } from '@/domain/customers/Customer'
import type { CustomerData } from '@/domain/customers/CustomerRepository'
import { container } from '@/infrastructure/di/container'
import CustomerForm from '../components/CustomerForm.vue'
import CustomerList from '../components/CustomerList.vue'
import { useCustomers } from '../composables/useCustomers'
const { tr } = useI18n()

const { customers, loading, error, load, create, update, remove } = useCustomers(container)
const editing = ref<Customer | null>(null)

onMounted(load)

async function save(data: CustomerData) {
  if (editing.value) {
    await update(editing.value.id, data)
    editing.value = null
  } else {
    await create(data)
  }
}
</script>

<template>
  <main>
    <h1>{{ tr('customers.clientes') }}</h1>
    <p v-if="error" role="alert" data-test="error">{{ error }}</p>
    <CustomerForm
      :initial="editing ? { name: editing.name, email: editing.email.value } : undefined"
      @submit="save"
      @cancel="editing = null"
    />
    <p v-if="loading" data-test="loading">{{ tr('customers.carregando') }}</p>
    <CustomerList :customers="customers" @edit="editing = $event" @remove="remove($event.id)" />
  </main>
</template>
