import { ChevronDown, ChevronUp, Palette } from 'lucide-react'
import { useState } from 'react'
import type { ColorLegendEntry } from '../domain/models.ts'

export function ColorIndexToggle({
  colorLegend,
  className = 'toolbar-color-index',
}: {
  colorLegend: ColorLegendEntry[]
  className?: string
}) {
  const [collapsed, setCollapsed] = useState(true)

  if (!colorLegend.length) {
    return null
  }

  return (
    <div className={collapsed ? `${className} collapsed` : className}>
      <button
        type="button"
        className="color-index-toggle"
        data-tour="color-index"
        aria-expanded={!collapsed}
        title="Color index"
        onClick={() => setCollapsed((value) => !value)}
      >
        <Palette size={14} />
        <span>Color index</span>
        {collapsed ? <ChevronDown size={14} /> : <ChevronUp size={14} />}
      </button>
      {!collapsed && (
        <div className="color-index-popover" aria-label="Classified color index">
          <div className="color-index-list">
            {colorLegend.map((entry) => (
              <div className="color-index-row" key={`${entry.label}-${entry.color.join('-')}`}>
                <span
                  className="color-swatch"
                  style={{ backgroundColor: `rgb(${entry.color.join(',')})` }}
                />
                <span>{entry.label}</span>
                <small>{entry.count}</small>
              </div>
            ))}
          </div>
        </div>
      )}
    </div>
  )
}
