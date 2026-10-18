<script setup lang="ts">
import { ref, watch } from 'vue'
import type { CustomerData } from '@/domain/customers/CustomerRepository'

const props = defineProps<{ initial?: CustomerData }>()
const emit = defineEmits<{ submit: [data: CustomerData]; cancel: [] }>()

const name = ref(props.initial?.name ?? '')
const email = ref(props.initial?.email ?? '')

watch(
  () => props.initial,
  (value) => {
    name.value = value?.name ?? ''
    email.value = value?.email ?? ''
  },
)

function onSubmit() {
  emit('submit', { name: name.value, email: email.value })
  if (!props.initial) {
    name.value = ''
    email.value = ''
  }
}
</script>

<template>
  <form data-test="customer-form" @submit.prevent="onSubmit">
    <input v-model="name" data-test="name" placeholder="Nome" required />
    <input v-model="email" data-test="email" type="email" placeholder="E-mail" required />
    <button type="submit" data-test="submit">{{ initial ? 'Salvar' : 'Adicionar' }}</button>
    <button v-if="initial" type="button" data-test="cancel" @click="emit('cancel')">Cancelar</button>
  </form>
</template>
