import { describe, expect, it } from 'vitest'
import { assignCircularColors, DONUT_COLORS } from './chartPalette'

function expectCircularNeighborsToDiffer(colors: string[]) {
  for (let index = 0; index < colors.length; index++) {
    expect(colors[index]).not.toBe(colors[(index + 1) % colors.length])
  }
}

describe('assignCircularColors', () => {
  it('keeps all eleven visible donut segments distinct', () => {
    const colors = assignCircularColors(11)

    expect(new Set(colors).size).toBe(11)
    expectCircularNeighborsToDiffer(colors)
  })

  it('separates neighbors after the palette wraps', () => {
    const colors = assignCircularColors(25)

    expectCircularNeighborsToDiffer(colors)
  })

  it('ignores duplicate palette entries before assigning', () => {
    const colors = assignCircularColors(5, ['pink', 'pink', 'cyan', 'amber'])

    expectCircularNeighborsToDiffer(colors)
  })

  it('defines enough high-contrast tokens for top ten plus other', () => {
    expect(DONUT_COLORS).toHaveLength(12)
  })
})
