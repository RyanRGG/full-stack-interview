const paths = {
  dashboard: 'M4 11 12 4l8 7v8a1 1 0 0 1-1 1h-4v-6H9v6H5a1 1 0 0 1-1-1z',
  study: 'M12 6c-2-1.500-5-2-8-2v14c3 0 6 .5 8 2 2-1.500 5-2 8-2V4c-3 0-6 .5-8 2zm0 0v14',
  practice: 'M9 3h6M12 9v4l2.500 2M12 21a8 8 0 1 0 0-16 8 8 0 0 0 0 16z',
  coding: 'm8 7-5 5 5 5M16 7l5 5-5 5M13.500 5l-3 14',
  mock: 'M4 5h16v11h-9l-5 4v-4H4zM8 9h8M8 12h5',
  progress: 'M5 20v-6M12 20V5M19 20v-10',
  settings: 'M4 7h9M17 7h3M4 17h3M11 17h9M15 5v4M9 15v4',
  admin: 'M12 3 5 6v5c0 5 3 8 7 10 4-2 7-5 7-10V6zM9 12l2 2 4-4',
  more: 'M5 12h.01M12 12h.01M19 12h.01',
}

export type IconName = keyof typeof paths

export function Icon({ name }: { name: IconName }) {
  return (
    <svg className={`icon icon-${name}`} viewBox="0 0 24 24" aria-hidden="true">
      <path d={paths[name]} />
    </svg>
  )
}
