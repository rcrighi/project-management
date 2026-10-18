<script setup lang="ts">
import { reactive, watch } from 'vue'
import { parseMoney, type Resource, type ResourceInput } from '@/domain/resources/Resource'
import FormField from './FormField.vue'

const props = defineProps<{ open: boolean; resource: Resource | null; error?: string; saving?: boolean }>()
const emit = defineEmits<{ close: []; save: [input: ResourceInput] }>()

const form = reactive({ name: '', role: '', rate: '' })

watch(() => props.open, (open) => {
  if (!open) return
  const r = props.resource
  Object.assign(form, { name: r?.name ?? '', role: r?.role ?? '', rate: r ? r.hourlyRate.toFixed(2).replace('.', ',') : '' })
})

const submit = () => emit('save', { name: form.name, role: form.role, hourlyRate: form.rate.trim() ? parseMoney(form.rate) : 0 })
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="res-backdrop" data-test="resource-modal" @click.self="emit('close')">
      <form class="res" novalidate @submit.prevent="submit">
        <button type="button" class="res-x" aria-label="Fechar" @click="emit('close')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
        </button>
        <div class="res-hero">
          <span class="res-title">{{ resource ? 'Editar recurso' : 'Novo recurso' }}</span>
          <p class="res-subtitle">O valor por hora é usado no custo estimado dos projetos.</p>
        </div>
        <div class="res-body">
          <FormField label="Nome" required>
            <input v-model="form.name" data-test="resource-name" class="app-field-input" type="text" maxlength="100" placeholder="ex.: Ana Souza" />
          </FormField>
          <FormField label="Função">
            <input v-model="form.role" data-test="resource-role" class="app-field-input" type="text" maxlength="100" placeholder="ex.: Desenvolvedora" />
          </FormField>
          <FormField label="Valor por hora (R$)" required>
            <input v-model="form.rate" data-test="resource-rate" class="app-field-input" type="text" inputmode="decimal" placeholder="ex.: 120,00" />
          </FormField>
          <p v-if="error" class="res-erro" role="alert" data-test="resource-error">{{ error }}</p>
        </div>
        <div class="res-footer">
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">Cancelar</button>
          <button type="submit" class="app-btn app-btn--primary" data-test="resource-save" :disabled="saving">{{ saving ? 'Salvando...' : 'Salvar' }}</button>
        </div>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.res-backdrop { position: fixed; inset: 0; z-index: 50; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151580; backdrop-filter: blur(3px); }
.res { position: relative; width: 28rem; max-width: calc(100vw - 2rem); max-height: calc(100vh - 2rem); overflow-y: auto; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); }
.res-x { position: absolute; top: 0.7rem; right: 0.7rem; z-index: 1; display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: #fff; cursor: pointer; background-color: #ffffff2e; border: none; border-radius: 50%; }
.res-x:hover { background-color: #ffffff4d; }
.res-hero { display: flex; flex-direction: column; gap: 0.35rem; padding: 1.4rem 1.75rem 1.1rem; color: #fff; background: linear-gradient(135deg, #6e3f75 0%, #d6b98c 100%); }
.res-title { font-size: 1.15rem; font-weight: 800; letter-spacing: -0.01em; }
.res-subtitle { margin: 0; font-size: 0.83rem; color: #ffffffde; }
.res-body { display: flex; flex-direction: column; gap: 1rem; padding: 1.35rem 1.5rem; }
.res-erro { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.res-footer { display: flex; justify-content: flex-end; gap: 0.75rem; padding: 0.9rem 1.5rem 1.25rem; }
</style>
