<script setup lang="ts">
import type { Customer } from '@/domain/customers/Customer'

defineProps<{ customers: Customer[] }>()
defineEmits<{ edit: [customer: Customer]; remove: [customer: Customer] }>()
</script>

<template>
  <p v-if="customers.length === 0" data-test="empty">Nenhum cliente cadastrado.</p>
  <ul v-else data-test="customer-list">
    <li v-for="customer in customers" :key="customer.id" data-test="customer-item">
      <span>{{ customer.name }} — {{ customer.email.value }}</span>
      <button data-test="edit" @click="$emit('edit', customer)">Editar</button>
      <button data-test="remove" @click="$emit('remove', customer)">Excluir</button>
    </li>
  </ul>
</template>
