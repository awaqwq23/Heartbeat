export const DONUT_COLORS = [
  'var(--donut-1)',
  'var(--donut-2)',
  'var(--donut-3)',
  'var(--donut-4)',
  'var(--donut-5)',
  'var(--donut-6)',
  'var(--donut-7)',
  'var(--donut-8)',
  'var(--donut-9)',
  'var(--donut-10)',
  'var(--donut-11)',
  'var(--donut-12)',
] as const

/**
 * 给圆环分配颜色。除了线性相邻，还会检查最后一段与第一段这组首尾邻居。
 */
export function assignCircularColors(
  count: number,
  palette: readonly string[] = DONUT_COLORS,
): string[] {
  if (count <= 0) return []

  const colors = [...new Set(palette)]
  if (colors.length < 2 && count > 1) {
    throw new Error('A circular chart with multiple segments needs at least two colors')
  }

  const assigned = Array.from({ length: count }, (_, index) => colors[index % colors.length])
  if (count > 1 && assigned[assigned.length - 1] === assigned[0]) {
    const replacement = colors.find(color =>
      color !== assigned[0] && color !== assigned[count - 2])
    if (!replacement) {
      throw new Error('The palette cannot separate every adjacent circular segment')
    }
    assigned[count - 1] = replacement
  }

  return assigned
}
