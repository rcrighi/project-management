<script setup lang="ts">
import { useI18n } from '../i18n'
import type { Customer } from '@/domain/customers/Customer'
const { tr } = useI18n()

defineProps<{ customers: Customer[] }>()
defineEmits<{ edit: [customer: Customer]; remove: [customer: Customer] }>()
</script>

<template>
  <p v-if="customers.length === 0" data-test="empty">{{ tr('customerList.nenhumClienteCadastrado') }}</p>
  <ul v-else data-test="customer-list">
    <li v-for="customer in customers" :key="customer.id" data-test="customer-item">
      <span>{{ customer.name }} — {{ customer.email.value }}</span>
      <button data-test="edit" @click="$emit('edit', customer)">{{ tr('common.editar') }}</button>
      <button data-test="remove" @click="$emit('remove', customer)">{{ tr('common.excluir') }}</button>
    </li>
  </ul>
</template>
