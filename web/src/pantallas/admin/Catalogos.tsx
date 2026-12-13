import { ArrowDown, ArrowUp, Plus } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { useCatalogosAdmin, useCrearValor, useEditarValor, useOrdenarLista, type Traducciones, type ValorAdmin } from '@/api/admin'
import type { ListaCatalogo } from '@/api/catalogos'
import { Chip } from '@/componentes/Carro'
import { Cargando, MensajeError } from '@/componentes/Marco'

const LISTAS: ListaCatalogo[] = [
  'ProblemasSoldadura', 'ProblemasPintura', 'ProblemasEnsamble', 'ProblemasMadc',
  'AnomaliasPista', 'AnomaliasGuaje', 'AnomaliasPesd', 'PlanesVigilancia', 'ChequeoEntrega', 'PiezasIntervenidas',
]
const IDIOMAS = ['pt', 'en', 'ko', 'fr'] as const
type Textos = Record<(typeof IDIOMAS)[number], string>

// Lo que se escribe en cada idioma, como se guarda: sin espacios sobrantes y vacío = sin traducción.
const traducciones = (x: Textos) => Object.fromEntries(IDIOMAS.map((i) => [i, x[i].trim() || null])) as unknown as Traducciones

// Las listas que define calidad. El texto en español queda en la historia de cada carro y no se edita:
// para corregirlo se desactiva y se agrega otro. Las traducciones se pueden corregir cuando haga falta.
export function Catalogos() {
  const { t } = useTranslation()
  const catalogos = useCatalogosAdmin()
  const ordenar = useOrdenarLista()
  const [lista, setLista] = useState<ListaCatalogo>('ProblemasSoldadura')
  const valores = (catalogos.data ?? []).filter((v) => v.lista === lista).sort((a, b) => a.orden - b.orden)
  const activos = valores.filter((v) => v.activo)
  const inactivos = valores.filter((v) => !v.activo)

  const mover = (v: ValorAdmin, paso: -1 | 1) => {
    const ids = valores.map((x) => x.id)
    const i = ids.indexOf(v.id)
    const j = i + paso
    if (j < 0 || j >= ids.length) return
    ;[ids[i], ids[j]] = [ids[j], ids[i]]
    ordenar.mutate({ lista, ids })
  }

  return (
    <div className="grid items-start gap-5 md:grid-cols-[230px_1fr]">
      <nav className="flex flex-col border-t border-g300" aria-label={t('admin.catalogos.listas')}>
        {LISTAS.map((l) => (
          <button key={l} onClick={() => setLista(l)} aria-pressed={lista === l}
            className={`min-h-12 border-b border-g300 px-2 py-2.5 text-left text-sm font-bold ${lista === l ? 'bg-amarillo' : 'hover:bg-g100'}`}>
            {t(`admin.listas.${l}`)}
          </button>
        ))}
      </nav>

      <div className="flex flex-col gap-3">
        <h1 className="titulo">{t(`admin.listas.${lista}`)}</h1>
        <p className="apagado -mt-2">{t(`admin.ayudaLista.${lista}`)} {t('admin.catalogos.textoFijo')}</p>
        {catalogos.isPending && <Cargando />}
        <MensajeError error={catalogos.error ?? ordenar.error} />

        <div className="flex flex-col gap-2">
          {activos.map((v, i) => (
            <Fila key={`${v.id}-${v.pt}-${v.en}-${v.ko}-${v.fr}-${v.activo}`} valor={v}
              arriba={i > 0 ? () => mover(v, -1) : undefined} abajo={i < activos.length - 1 ? () => mover(v, 1) : undefined} ocupado={ordenar.isPending} />
          ))}
        </div>
        <Agregar key={lista} lista={lista} />

        {inactivos.length > 0 && (
          <details>
            <summary className="apagado cursor-pointer py-2">{t('admin.catalogos.inactivos', { count: inactivos.length })}</summary>
            <div className="flex flex-col gap-2">
              {inactivos.map((v) => <Fila key={`${v.id}-${v.activo}`} valor={v} />)}
            </div>
          </details>
        )}
      </div>
    </div>
  )
}

function Fila({ valor, arriba, abajo, ocupado }: { valor: ValorAdmin; arriba?: () => void; abajo?: () => void; ocupado?: boolean }) {
  const { t } = useTranslation()
  const editar = useEditarValor()
  const [tr, setTr] = useState(Object.fromEntries(IDIOMAS.map((i) => [i, valor[i] ?? ''])) as Textos)
  const cambio = IDIOMAS.some((i) => tr[i] !== (valor[i] ?? ''))
  const guardar = (activo: boolean) => editar.mutate({ id: valor.id, activo, ...traducciones(tr) })

  return (
    <div className={`border p-3 ${valor.activo ? 'border-g400' : 'border-g300 bg-g100'}`}>
      <div className="flex items-center gap-2">
        <b className="min-w-0 flex-1 text-[15px]" lang="es">{valor.texto}</b>
        {!valor.activo && <Chip tono="neutro">{t('admin.catalogos.inactivo')}</Chip>}
        {valor.activo && (
          <span className="flex gap-1">
            <button className="btn min-h-12 px-2 py-1" disabled={!arriba || ocupado} onClick={arriba} aria-label={t('admin.catalogos.subir')}><ArrowUp size={16} aria-hidden /></button>
            <button className="btn min-h-12 px-2 py-1" disabled={!abajo || ocupado} onClick={abajo} aria-label={t('admin.catalogos.bajar')}><ArrowDown size={16} aria-hidden /></button>
          </span>
        )}
      </div>
      <div className="mt-2 grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
        {IDIOMAS.map((i) => (
          <label key={i} className="flex flex-col gap-0.5 text-[12px] text-g600">
            {t(`admin.idiomas.${i}`)}
            <input className="campo min-h-10 py-1.5 text-sm" lang={i} value={tr[i]} onChange={(e) => setTr((x) => ({ ...x, [i]: e.target.value }))} />
          </label>
        ))}
      </div>
      <MensajeError error={editar.error} />
      <div className="mt-2 flex flex-wrap gap-2">
        {cambio && <button className="btn btn-prim min-h-12 px-3 py-1.5" disabled={editar.isPending} aria-busy={editar.isPending} onClick={() => guardar(valor.activo)}>{t('admin.catalogos.guardar')}</button>}
        <button className="btn min-h-12 px-3 py-1.5" disabled={editar.isPending} aria-busy={editar.isPending} onClick={() => guardar(!valor.activo)}>
          {valor.activo ? t('admin.catalogos.desactivar') : t('admin.catalogos.activar')}
        </button>
      </div>
    </div>
  )
}

function Agregar({ lista }: { lista: ListaCatalogo }) {
  const { t } = useTranslation()
  const crear = useCrearValor()
  const vacio = { texto: '', pt: '', en: '', ko: '', fr: '' }
  const [v, setV] = useState(vacio)
  const enviar = (e: FormEvent) => {
    e.preventDefault()
    crear.mutate({ lista, texto: v.texto, ...traducciones(v) }, { onSuccess: () => setV(vacio) })
  }
  return (
    <form onSubmit={enviar} className="flex flex-col gap-2 border border-dashed border-negro p-3">
      <b>{t('admin.catalogos.agregar')}</b>
      <label className="flex flex-col gap-0.5 text-[12px] text-g600">
        {t('admin.idiomas.es')}
        <input className="campo" lang="es" value={v.texto} maxLength={120} onChange={(e) => setV((x) => ({ ...x, texto: e.target.value }))} required />
      </label>
      <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
        {IDIOMAS.map((i) => (
          <label key={i} className="flex flex-col gap-0.5 text-[12px] text-g600">
            {t(`admin.idiomas.${i}`)}
            <input className="campo min-h-10 py-1.5 text-sm" lang={i} value={v[i]} onChange={(e) => setV((x) => ({ ...x, [i]: e.target.value }))} />
          </label>
        ))}
      </div>
      <p className="text-[13px] text-g600">{t('admin.catalogos.sinTraduccion')}</p>
      <MensajeError error={crear.error} />
      <button className="btn btn-prim self-start" disabled={crear.isPending || !v.texto.trim()} aria-busy={crear.isPending}><Plus aria-hidden /> {t('admin.catalogos.agregarBoton')}</button>
    </form>
  )
}
