// Marca de la aplicación: la tarjeta reutilizable con el visto bueno. Toma el color del texto, así sirve en día y noche.
export function Marca({ className = '' }: { className?: string }) {
  return (
    <svg viewBox="0 0 20 30" className={className} role="img" aria-label="Etiqueta de calidad digital">
      <rect x="1.2" y="1.2" width="17.6" height="27.6" rx="2.6" fill="none" stroke="currentColor" strokeWidth="2.2" />
      <rect x="6.5" y="4.4" width="7" height="2" rx="1" fill="currentColor" />
      <path d="M4.6 16.2l3.6 3.6 7.2-7.6" fill="none" stroke="currentColor" strokeWidth="2.6" strokeLinecap="square" />
    </svg>
  )
}
