<script setup lang="ts">
import { useI18n } from '../i18n'
import { ref, watch } from 'vue'
import type { ProjectGroup } from '@/domain/projects/Project'
import { groupOptions } from '@/domain/projects/ProjectRules'
import FormField from './FormField.vue'
const { tr } = useI18n()

const props = defineProps<{ open: boolean; groups: ProjectGroup[]; parentId: string | null; error?: string; saving?: boolean }>()
const emit = defineEmits<{ close: []; save: [name: string, parentId: string | null] }>()

const name = ref('')
const parent = ref('')

watch(() => props.open, (open) => {
  if (!open) return
  name.value = ''
  parent.value = props.parentId ?? ''
})

const submit = () => name.value.trim() && emit('save', name.value, parent.value || null)
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="grupo-modal-backdrop" data-test="group-modal" @click.self="emit('close')">
      <form class="grupo-modal" novalidate @submit.prevent="submit">
        <div class="grupo-modal-header">
          <span>{{ tr('groupModal.novoGrupo') }}</span>
          <button type="button" class="grupo-modal-close" :aria-label="tr('common.fechar')" @click="emit('close')">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
          </button>
        </div>
        <div class="grupo-modal-body">
          <FormField :label="tr('groupModal.nomeDoGrupo')" required>
            <input v-model="name" data-test="group-name" class="app-field-input" type="text" :placeholder="tr('groupModal.digiteONomeDoGrupo')" autofocus />
          </FormField>
          <FormField :label="tr('groupModal.grupoSuperior')">
            <select v-model="parent" data-test="group-parent" class="app-field-select">
              <option value="">{{ tr('groupModal.nenhumGrupoRaiz') }}</option>
              <option v-for="o in groupOptions(groups)" :key="o.id" :value="o.id">{{ o.label }}</option>
            </select>
          </FormField>
          <p v-if="error" class="grupo-modal-erro" role="alert" data-test="group-error">{{ error }}</p>
        </div>
        <div class="grupo-modal-actions">
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn app-btn--primary" data-test="group-save" :disabled="!name.trim() || saving">{{ tr('groupModal.criar') }}</button>
        </div>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.grupo-modal-backdrop { position: fixed; inset: 0; z-index: 50; display: flex; align-items: center; justify-content: center; background-color: #14181c73; }
.grupo-modal { width: 24rem; max-width: calc(100vw - 2rem); overflow: hidden; background-color: var(--c-surface); border-radius: 0.5rem; box-shadow: 0 20px 50px #00000040; }
.grupo-modal-header { display: flex; align-items: center; justify-content: space-between; padding: 0.9rem 1.1rem; font-weight: 700; color: #2c2a28; background-color: #f7f6f6; border-bottom: 1px solid #e9e8e7; }
.grupo-modal-close { display: inline-flex; align-items: center; justify-content: center; width: 1.6rem; height: 1.6rem; color: #54504c; cursor: pointer; background: none; border: none; border-radius: 50%; }
.grupo-modal-close:hover { background-color: #e9e8e7; }
.grupo-modal-body { display: flex; flex-direction: column; gap: 1.1rem; padding: 1.25rem 1.1rem; }
.grupo-modal-erro { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.grupo-modal-actions { display: flex; justify-content: flex-end; gap: 0.75rem; padding: 0.9rem 1.1rem; background-color: #f7f6f6; border-top: 1px solid #e9e8e7; }
</style>
