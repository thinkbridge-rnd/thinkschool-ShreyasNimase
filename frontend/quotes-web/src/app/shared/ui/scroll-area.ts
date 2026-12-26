// The app shell's <main>: the only element that scrolls, and it starts below the header.
export function scrollAreaOf(element: HTMLElement): HTMLElement | null {
  return element.closest('main');
}
