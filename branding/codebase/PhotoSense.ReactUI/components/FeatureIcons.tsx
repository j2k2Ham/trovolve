import React from 'react';

/** The features that have an icon of their own. */
export type FeatureIconName = 'duplicates' | 'similar' | 'organize' | 'places' | 'timeline' | 'backup' | 'vault' | 'compress' | 'swipe' | 'search' | 'removed' | 'best'
  | 'library' | 'fixing' | 'screenshots' | 'blurry' | 'bursts' | 'videos' | 'lock' | 'undo'
  | 'eyes' | 'memes' | 'receipts' | 'messaging'
  // Standard controls
  | 'settings' | 'share' | 'delete' | 'close' | 'chevronLeft' | 'chevronRight' | 'chevronUp' | 'chevronDown' | 'check'
  | 'arrowLeft' | 'add' | 'moreVertical' | 'moreHorizontal' | 'arrowRight' | 'sort' | 'caret' | 'filter' | 'sidebar' | 'map' | 'list' | 'info' | 'warning' | 'shield' | 'wifi' | 'clock' | 'play' | 'photo' | 'server' | 'home' | 'phone' | 'tablet' | 'faceId' | 'fingerprint';

/** Each feature's name, as the app says it. */
export const FEATURE_NAMES: Record<FeatureIconName, string> = {
  duplicates: 'Duplicates',
  similar: 'Similar shots',
  organize: 'Organize',
  places: 'Places',
  timeline: 'Timeline',
  backup: 'Backup',
  vault: 'Hidden vault',
  compress: 'Compress',
  swipe: 'Swipe to clean',
  search: 'Search',
  removed: 'Removed',
  best: 'Best copy',
  library: 'Library',
  fixing: 'Needs fixing',
  screenshots: 'Screenshots',
  blurry: 'Blurry',
  bursts: 'Bursts',
  videos: 'Large videos',
  lock: 'Lock',
  undo: 'Undo',
  eyes: 'Closed eyes',
  memes: 'Memes',
  receipts: 'Receipts and documents',
  messaging: 'Messaging apps',
  settings: 'Settings',
  share: 'Share',
  delete: 'Delete',
  close: 'Close',
  chevronLeft: 'Chevron left',
  chevronRight: 'Chevron right',
  chevronUp: 'Chevron up',
  chevronDown: 'Chevron down',
  check: 'Check',
  arrowLeft: 'Back',
  add: 'Add',
  moreVertical: 'More vertical',
  moreHorizontal: 'More horizontal',
  arrowRight: 'Arrow right',
  sort: 'Sort',
  caret: 'Dropdown',
  filter: 'Filter',
  sidebar: 'Sidebar',
  map: 'Map',
  list: 'List',
  info: 'Info',
  warning: 'Warning',
  shield: 'Shield',
  wifi: 'Wi-Fi',
  clock: 'Recent',
  play: 'Play',
  photo: 'Photo',
  server: 'Server',
  home: 'Home',
  phone: 'Phone',
  tablet: 'Tablet',
  faceId: 'Face ID',
  fingerprint: 'Fingerprint',
};

// Each drawing on a 24-unit grid, in one color with lighter layers for depth, the way the Trovolve mark is built.
const drawings: Record<FeatureIconName, React.ReactNode> = {
  duplicates: <><rect x="3" y="3" width="12" height="14" rx="2.5" fill="currentColor" opacity="0.4" /><rect x="9" y="7" width="12" height="14" rx="2.5" fill="currentColor" /></>,
  similar: <><rect x="6" y="5" width="12" height="14" rx="2.5" fill="currentColor" opacity="0.3" transform="rotate(-14 12 12)" /><rect x="6" y="5" width="12" height="14" rx="2.5" fill="currentColor" opacity="0.55" transform="rotate(7 12 12)" /><rect x="6" y="5" width="12" height="14" rx="2.5" fill="currentColor" /></>,
  organize: <><path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v1H3Z" fill="currentColor" opacity="0.45" /><rect x="3" y="9" width="18" height="11" rx="2.2" fill="currentColor" /></>,
  places: <><ellipse cx="12" cy="20.5" rx="5.5" ry="1.6" fill="currentColor" opacity="0.35" /><path d="M12 20.5C11.4 20.5 5 14.4 5 9.8a7 7 0 0 1 14 0C19 14.4 12.6 20.5 12 20.5ZM12 7.2a2.6 2.6 0 1 0 0 5.2a2.6 2.6 0 1 0 0-5.2Z" fill="currentColor" fillRule="evenodd" /></>,
  timeline: <><rect x="7.5" y="3.5" width="9" height="3.2" rx="1.6" fill="currentColor" opacity="0.3" /><rect x="4" y="8.3" width="16" height="3.2" rx="1.6" fill="currentColor" opacity="0.55" /><rect x="6" y="13.1" width="12" height="3.2" rx="1.6" fill="currentColor" opacity="0.8" /><rect x="9" y="17.9" width="6" height="3.2" rx="1.6" fill="currentColor" /></>,
  backup: <><rect x="3" y="14" width="18" height="7" rx="2.2" fill="currentColor" opacity="0.4" /><path d="M12 16V4.5M7.5 9L12 4.5L16.5 9" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" /></>,
  vault: <><path d="M8 10.5V8a4 4 0 0 1 8 0v2.5" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" opacity="0.5" /><path d="M7.5 10h9a2.5 2.5 0 0 1 2.5 2.5v6a2.5 2.5 0 0 1-2.5 2.5h-9a2.5 2.5 0 0 1-2.5-2.5v-6a2.5 2.5 0 0 1 2.5-2.5ZM12 13.2l1.8 2.3l-1.8 2.3l-1.8-2.3Z" fill="currentColor" fillRule="evenodd" /></>,
  compress: <><rect x="3.2" y="3.2" width="17.6" height="17.6" rx="3" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" strokeDasharray="3 2.6" opacity="0.55" /><rect x="8" y="8" width="8" height="8" rx="1.8" fill="currentColor" /></>,
  swipe: <><rect x="4" y="5" width="11" height="15" rx="2.5" fill="currentColor" opacity="0.35" transform="rotate(-12 9.5 12.5)" /><rect x="9" y="4" width="11" height="15" rx="2.5" fill="currentColor" transform="rotate(10 14.5 11.5)" /></>,
  search: <><circle cx="10.5" cy="10.5" r="5.2" fill="currentColor" opacity="0.3" /><circle cx="10.5" cy="10.5" r="6.2" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" /><path d="M15.2 15.2L20 20" fill="none" stroke="currentColor" strokeWidth="3" strokeLinecap="round" strokeLinejoin="round" /></>,
  removed: <><path d="M9 4.5L4.5 9L9 13.5" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" /><path d="M4.5 9H14a5.5 5.5 0 0 1 0 11H9.5" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" opacity="0.55" /></>,
  best: <><polygon points="7.5,4.5 16.5,4.5 20.5,9.5 3.5,9.5" fill="currentColor" stroke="currentColor" strokeWidth="1" strokeLinejoin="round" opacity="0.55" /><polygon points="3.5,11.2 20.5,11.2 12,20.5" fill="currentColor" stroke="currentColor" strokeWidth="1" strokeLinejoin="round" /></>,
  library: <><path d="M5 3H9.2A2 2 0 0 1 11.2 5V9.2A2 2 0 0 1 9.2 11.2H5A2 2 0 0 1 3 9.2V5A2 2 0 0 1 5 3Z" fill="currentColor" opacity="0.3" /><path d="M14.8 3H19A2 2 0 0 1 21 5V9.2A2 2 0 0 1 19 11.2H14.8A2 2 0 0 1 12.8 9.2V5A2 2 0 0 1 14.8 3Z" fill="currentColor" opacity="0.55" /><path d="M5 12.8H9.2A2 2 0 0 1 11.2 14.8V19A2 2 0 0 1 9.2 21H5A2 2 0 0 1 3 19V14.8A2 2 0 0 1 5 12.8Z" fill="currentColor" opacity="0.8" /><path d="M14.8 12.8H19A2 2 0 0 1 21 14.8V19A2 2 0 0 1 19 21H14.8A2 2 0 0 1 12.8 19V14.8A2 2 0 0 1 14.8 12.8Z" fill="currentColor" /></>,
  fixing: <><path d="M5.5 3H14.5A2.5 2.5 0 0 1 17 5.5V14.5A2.5 2.5 0 0 1 14.5 17H5.5A2.5 2.5 0 0 1 3 14.5V5.5A2.5 2.5 0 0 1 5.5 3Z" fill="currentColor" opacity="0.4" /><path d="M11 16.5a5.5 5.5 0 1 0 11 0a5.5 5.5 0 1 0 -11 0ZM15.4 13.3a1.1 1.1 0 0 1 2.2 0V16.6a1.1 1.1 0 0 1-2.2 0ZM16.5 18.2a1.15 1.15 0 1 0 0 2.3a1.15 1.15 0 1 0 0-2.3Z" fill="currentColor" fillRule="evenodd" /></>,
  screenshots: <><path d="M8.5 2.5H15.5A3 3 0 0 1 18.5 5.5V18.5A3 3 0 0 1 15.5 21.5H8.5A3 3 0 0 1 5.5 18.5V5.5A3 3 0 0 1 8.5 2.5Z" fill="currentColor" opacity="0.35" /><path d="M8.8 10V7.8H11M15.2 10V7.8H13M8.8 14V16.2H11M15.2 14V16.2H13" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" /></>,
  blurry: <><path d="M3 12a9 9 0 1 0 18 0a9 9 0 1 0 -18 0Z" fill="currentColor" opacity="0.2" /><path d="M4.8 12a7.2 7.2 0 1 0 14.4 0a7.2 7.2 0 1 0 -14.4 0Z" fill="currentColor" opacity="0.45" /><path d="M6.6 12a5.4 5.4 0 1 0 10.8 0a5.4 5.4 0 1 0 -10.8 0Z" fill="currentColor" opacity="0.75" /><path d="M8.2 12a3.8 3.8 0 1 0 7.6 0a3.8 3.8 0 1 0 -7.6 0Z" fill="currentColor" /></>,
  bursts: <><path d="M10.9 3H18.6A2.4 2.4 0 0 1 21 5.4V13.1A2.4 2.4 0 0 1 18.6 15.5H10.9A2.4 2.4 0 0 1 8.5 13.1V5.4A2.4 2.4 0 0 1 10.9 3Z" fill="currentColor" opacity="0.3" /><path d="M8.15 5.75H15.85A2.4 2.4 0 0 1 18.25 8.15V15.85A2.4 2.4 0 0 1 15.85 18.25H8.15A2.4 2.4 0 0 1 5.75 15.85V8.15A2.4 2.4 0 0 1 8.15 5.75Z" fill="currentColor" opacity="0.55" /><path d="M5.4 8.5H13.1A2.4 2.4 0 0 1 15.5 10.9V18.6A2.4 2.4 0 0 1 13.1 21H5.4A2.4 2.4 0 0 1 3 18.6V10.9A2.4 2.4 0 0 1 5.4 8.5ZM10.4 11L7.2 15.3H9.4L8.6 18.6L11.8 14.3H9.6Z" fill="currentColor" fillRule="evenodd" /></>,
  videos: <><path d="M3 8V4.5A1.5 1.5 0 0 1 4.5 3H8M16 3H19.5A1.5 1.5 0 0 1 21 4.5V8M21 16V19.5A1.5 1.5 0 0 1 19.5 21H16M8 21H4.5A1.5 1.5 0 0 1 3 19.5V16" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" opacity="0.5" /><path d="M8.7 7.5H15.3A2.2 2.2 0 0 1 17.5 9.7V14.3A2.2 2.2 0 0 1 15.3 16.5H8.7A2.2 2.2 0 0 1 6.5 14.3V9.7A2.2 2.2 0 0 1 8.7 7.5ZM10.6 9.9V14.1L14.2 12Z" fill="currentColor" fillRule="evenodd" /></>,
  lock: <><path d="M8 10.5V8a4 4 0 0 1 8 0v2.5" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" opacity="0.5" /><path d="M7.5 10H16.5A2.5 2.5 0 0 1 19 12.5V18.5A2.5 2.5 0 0 1 16.5 21H7.5A2.5 2.5 0 0 1 5 18.5V12.5A2.5 2.5 0 0 1 7.5 10ZM12 13a1.6 1.6 0 0 0-0.8 2.99V18a0.8 0.8 0 0 0 1.6 0V15.99A1.6 1.6 0 0 0 12 13Z" fill="currentColor" fillRule="evenodd" /></>,
  undo: <><path d="M4.6 12a7.4 7.4 0 1 0 2.17-5.23L4.5 9" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" opacity="0.55" /><path d="M4.5 4.5V9H9" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" /></>,
  eyes: <><path d="M3.5 10.5C7 5 17 5 20.5 10.5C17 16 7 16 3.5 10.5Z" fill="currentColor" opacity="0.3" /><path d="M3.5 10.5C7 16 17 16 20.5 10.5" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" /><path d="M6.3 13.7L4.9 16M10.2 15.1L9.7 17.8M13.8 15.1L14.3 17.8M17.7 13.7L19.1 16" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" opacity="0.55" /></>,
  memes: <><path d="M5.5 3H18.5A2.5 2.5 0 0 1 21 5.5V18.5A2.5 2.5 0 0 1 18.5 21H5.5A2.5 2.5 0 0 1 3 18.5V5.5A2.5 2.5 0 0 1 5.5 3Z" fill="currentColor" opacity="0.35" /><path d="M7.4 5.8H16.6A1.4 1.4 0 0 1 18 7.2V7.2A1.4 1.4 0 0 1 16.6 8.6H7.4A1.4 1.4 0 0 1 6 7.2V7.2A1.4 1.4 0 0 1 7.4 5.8Z" fill="currentColor" /><path d="M8.9 15.4H15.1A1.4 1.4 0 0 1 16.5 16.8V16.8A1.4 1.4 0 0 1 15.1 18.2H8.9A1.4 1.4 0 0 1 7.5 16.8V16.8A1.4 1.4 0 0 1 8.9 15.4Z" fill="currentColor" /></>,
  receipts: <><path d="M14.5 2.5H19A2 2 0 0 1 21 4.5V14.5A2 2 0 0 1 19 16.5H14.5A2 2 0 0 1 12.5 14.5V4.5A2 2 0 0 1 14.5 2.5Z" fill="currentColor" opacity="0.35" /><path d="M5.5 6H12.5A2 2 0 0 1 14.5 8V21.5L12.67 20.3L10.83 21.5L9.00 20.3L7.17 21.5L5.33 20.3L3.50 21.5V8A2 2 0 0 1 5.5 6ZM6.7 9.4H11.3A0.8 0.8 0 0 1 12.1 10.2V10.2A0.8 0.8 0 0 1 11.3 11H6.7A0.8 0.8 0 0 1 5.9 10.2V10.2A0.8 0.8 0 0 1 6.7 9.4ZM6.7 12.6H11.3A0.8 0.8 0 0 1 12.1 13.4V13.4A0.8 0.8 0 0 1 11.3 14.2H6.7A0.8 0.8 0 0 1 5.9 13.4V13.4A0.8 0.8 0 0 1 6.7 12.6ZM6.7 15.8H9A0.8 0.8 0 0 1 9.8 16.6V16.6A0.8 0.8 0 0 1 9 17.4H6.7A0.8 0.8 0 0 1 5.9 16.6V16.6A0.8 0.8 0 0 1 6.7 15.8Z" fill="currentColor" fillRule="evenodd" /></>,
  messaging: <><path d="M12 3H18A3 3 0 0 1 21 6V9A3 3 0 0 1 18 12H12A3 3 0 0 1 9 9V6A3 3 0 0 1 12 3ZM17.5 12L19.6 14.8L13.5 12Z" fill="currentColor" opacity="0.45" /><path d="M6 8.5H13A3 3 0 0 1 16 11.5V15.5A3 3 0 0 1 13 18.5H6A3 3 0 0 1 3 15.5V11.5A3 3 0 0 1 6 8.5ZM6 18.5L4.8 21.6L10 18.5ZM5.7 13.5a1.1 1.1 0 1 0 2.2 0a1.1 1.1 0 1 0 -2.2 0ZM8.4 13.5a1.1 1.1 0 1 0 2.2 0a1.1 1.1 0 1 0 -2.2 0ZM11.1 13.5a1.1 1.1 0 1 0 2.2 0a1.1 1.1 0 1 0 -2.2 0Z" fill="currentColor" fillRule="evenodd" /></>,
  settings: <><path d="M21.19 10.04L21.19 13.96L18.88 14.13L18.37 15.36L19.89 17.12L17.12 19.89L15.36 18.37L14.13 18.88L13.96 21.19L10.04 21.19L9.87 18.88L8.64 18.37L6.88 19.89L4.11 17.12L5.63 15.36L5.12 14.13L2.81 13.96L2.81 10.04L5.12 9.87L5.63 8.64L4.11 6.88L6.88 4.11L8.64 5.63L9.87 5.12L10.04 2.81L13.96 2.81L14.13 5.12L15.36 5.63L17.12 4.11L19.89 6.88L18.37 8.64L18.88 9.87ZM8.8 12a3.2 3.2 0 1 0 6.4 0a3.2 3.2 0 1 0 -6.4 0Z" fill="currentColor" fillRule="evenodd" /></>,
  share: <><path d="M8.9 10.6L15.1 6.9M8.9 13.4L15.1 17.1" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" opacity="0.5" /><path d="M14.5 5.5a3 3 0 1 0 6 0a3 3 0 1 0 -6 0Z" fill="currentColor" /><path d="M3.5 12a3 3 0 1 0 6 0a3 3 0 1 0 -6 0Z" fill="currentColor" /><path d="M14.5 18.5a3 3 0 1 0 6 0a3 3 0 1 0 -6 0Z" fill="currentColor" /></>,
  delete: <><path d="M5.8 9H18.2L17.2 19.2A2 2 0 0 1 15.2 21H8.8A2 2 0 0 1 6.8 19.2Z" fill="currentColor" opacity="0.45" /><path d="M4 6.3H20M9.5 6.3V4.8A1 1 0 0 1 10.5 3.8H13.5A1 1 0 0 1 14.5 4.8V6.3" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" /></>,
  close: <><path d="M6.5 6.5L17.5 17.5M17.5 6.5L6.5 17.5" fill="none" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round" /></>,
  chevronLeft: <><path d="M14.5 5.5L8 12L14.5 18.5" fill="none" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round" /></>,
  chevronRight: <><path d="M9.5 5.5L16 12L9.5 18.5" fill="none" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round" /></>,
  chevronUp: <><path d="M5.5 14.5L12 8L18.5 14.5" fill="none" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round" /></>,
  chevronDown: <><path d="M5.5 9.5L12 16L18.5 9.5" fill="none" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round" /></>,
  check: <><path d="M4.5 12.5L9.5 17.5L19.5 6.5" fill="none" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round" /></>,
  arrowLeft: <><path d="M19 12H5.5M11 6L5 12L11 18" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" /></>,
  add: <><path d="M12 5V19M5 12H19" fill="none" stroke="currentColor" strokeWidth="2.6" strokeLinecap="round" strokeLinejoin="round" /></>,
  moreVertical: <><path d="M10.1 5.5a1.9 1.9 0 1 0 3.8 0a1.9 1.9 0 1 0 -3.8 0Z" fill="currentColor" /><path d="M10.1 12a1.9 1.9 0 1 0 3.8 0a1.9 1.9 0 1 0 -3.8 0Z" fill="currentColor" /><path d="M10.1 18.5a1.9 1.9 0 1 0 3.8 0a1.9 1.9 0 1 0 -3.8 0Z" fill="currentColor" /></>,
  moreHorizontal: <><path d="M3.6 12a1.9 1.9 0 1 0 3.8 0a1.9 1.9 0 1 0 -3.8 0Z" fill="currentColor" /><path d="M10.1 12a1.9 1.9 0 1 0 3.8 0a1.9 1.9 0 1 0 -3.8 0Z" fill="currentColor" /><path d="M16.6 12a1.9 1.9 0 1 0 3.8 0a1.9 1.9 0 1 0 -3.8 0Z" fill="currentColor" /></>,
  arrowRight: <><path d="M5 12H18.5M13 6L19 12L13 18" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" /></>,
  sort: <><path d="M8 19V5M4 9L8 5L12 9" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" /><path d="M16 5V19M12 15L16 19L20 15" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" opacity="0.55" /></>,
  caret: <><path d="M6.5 9.5H17.5L12 15.5Z" fill="currentColor" /><path d="M6.5 9.5H17.5L12 15.5Z" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" /></>,
  filter: <><path d="M4 6.5H20M4 12H20M4 17.5H20" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" opacity="0.4" /><path d="M12.4 6.5a2.6 2.6 0 1 0 5.2 0a2.6 2.6 0 1 0 -5.2 0Z" fill="currentColor" /><path d="M5.9 12a2.6 2.6 0 1 0 5.2 0a2.6 2.6 0 1 0 -5.2 0Z" fill="currentColor" /><path d="M10.9 17.5a2.6 2.6 0 1 0 5.2 0a2.6 2.6 0 1 0 -5.2 0Z" fill="currentColor" /></>,
  sidebar: <><path d="M6 5H18A2.5 2.5 0 0 1 20.5 7.5V16.5A2.5 2.5 0 0 1 18 19H6A2.5 2.5 0 0 1 3.5 16.5V7.5A2.5 2.5 0 0 1 6 5Z" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" /><path d="M7 7.5H8.6A1 1 0 0 1 9.6 8.5V15.5A1 1 0 0 1 8.6 16.5H7A1 1 0 0 1 6 15.5V8.5A1 1 0 0 1 7 7.5Z" fill="currentColor" opacity="0.5" /></>,
  map: <><path d="M3.5 6.5L9 4.5V17.5L3.5 19.5Z" fill="currentColor" opacity="0.4" /><path d="M9 4.5L15 6.5V19.5L9 17.5Z" fill="currentColor" /><path d="M15 6.5L20.5 4.5V17.5L15 19.5Z" fill="currentColor" opacity="0.4" /></>,
  list: <><path d="M3.4 6.5a1.6 1.6 0 1 0 3.2 0a1.6 1.6 0 1 0 -3.2 0Z" fill="currentColor" opacity="0.55" /><path d="M3.4 12a1.6 1.6 0 1 0 3.2 0a1.6 1.6 0 1 0 -3.2 0Z" fill="currentColor" opacity="0.55" /><path d="M3.4 17.5a1.6 1.6 0 1 0 3.2 0a1.6 1.6 0 1 0 -3.2 0Z" fill="currentColor" opacity="0.55" /><path d="M9.5 6.5H20M9.5 12H20M9.5 17.5H20" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" /></>,
  info: <><path d="M2.5 12a9.5 9.5 0 1 0 19 0a9.5 9.5 0 1 0 -19 0ZM10.65 7.6a1.35 1.35 0 1 0 2.7 0a1.35 1.35 0 1 0 -2.7 0ZM12 10.3H12A1.1 1.1 0 0 1 13.1 11.4V16.6A1.1 1.1 0 0 1 12 17.7H12A1.1 1.1 0 0 1 10.9 16.6V11.4A1.1 1.1 0 0 1 12 10.3Z" fill="currentColor" fillRule="evenodd" /></>,
  warning: <><path d="M10.27 4.2A2 2 0 0 1 13.73 4.2L21.3 17.5A2 2 0 0 1 19.57 20.5H4.43A2 2 0 0 1 2.7 17.5ZM12 8.4H12A1.1 1.1 0 0 1 13.1 9.5V13.7A1.1 1.1 0 0 1 12 14.8H12A1.1 1.1 0 0 1 10.9 13.7V9.5A1.1 1.1 0 0 1 12 8.4ZM10.7 17.4a1.3 1.3 0 1 0 2.6 0a1.3 1.3 0 1 0 -2.6 0Z" fill="currentColor" fillRule="evenodd" /></>,
  shield: <><path d="M12 2.8V21.2C7.6 19.6 4.5 15.9 4.5 11.3V5.6Z" fill="currentColor" /><path d="M12 2.8L19.5 5.6V11.3C19.5 15.9 16.4 19.6 12 21.2Z" fill="currentColor" opacity="0.5" /></>,
  wifi: <><path d="M2.42 9.47A12.5 12.5 0 0 1 21.58 9.47" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" opacity="0.3" /><path d="M5.49 12.04A8.5 8.5 0 0 1 18.51 12.04" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" strokeLinejoin="round" opacity="0.6" /><path d="M10 17.5a2 2 0 1 0 4 0a2 2 0 1 0 -4 0Z" fill="currentColor" /></>,
  clock: <><path d="M3.5 12a8.5 8.5 0 1 0 17 0a8.5 8.5 0 1 0 -17 0Z" fill="currentColor" opacity="0.3" /><path d="M3.5 12a8.5 8.5 0 1 0 17 0a8.5 8.5 0 1 0 -17 0Z" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" /><path d="M12 7.5V12L15.2 14" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round" /></>,
  play: <><path d="M8 5.5V18.5L18.5 12Z" fill="currentColor" /><path d="M8 5.5V18.5L18.5 12Z" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" /></>,
  photo: <><path d="M5.5 4H18.5A2.5 2.5 0 0 1 21 6.5V17.5A2.5 2.5 0 0 1 18.5 20H5.5A2.5 2.5 0 0 1 3 17.5V6.5A2.5 2.5 0 0 1 5.5 4Z" fill="currentColor" opacity="0.35" /><path d="M3 16.5L8.5 10.5L13.2 15.4L15.8 12.8L21 17.6V17.5A2.5 2.5 0 0 1 18.5 20H5.5A2.5 2.5 0 0 1 3 17.5Z" fill="currentColor" /><path d="M14.6 8.5a1.9 1.9 0 1 0 3.8 0a1.9 1.9 0 1 0 -3.8 0Z" fill="currentColor" /></>,
  server: <><path d="M5.5 4H18.5A2 2 0 0 1 20.5 6V9A2 2 0 0 1 18.5 11H5.5A2 2 0 0 1 3.5 9V6A2 2 0 0 1 5.5 4ZM6.1 7.5a1.1 1.1 0 1 0 2.2 0a1.1 1.1 0 1 0 -2.2 0ZM11.2 6.8H16.3A0.7 0.7 0 0 1 17 7.5V7.5A0.7 0.7 0 0 1 16.3 8.2H11.2A0.7 0.7 0 0 1 10.5 7.5V7.5A0.7 0.7 0 0 1 11.2 6.8Z" fill="currentColor" opacity="0.5" fillRule="evenodd" /><path d="M5.5 13H18.5A2 2 0 0 1 20.5 15V18A2 2 0 0 1 18.5 20H5.5A2 2 0 0 1 3.5 18V15A2 2 0 0 1 5.5 13ZM6.1 16.5a1.1 1.1 0 1 0 2.2 0a1.1 1.1 0 1 0 -2.2 0ZM11.2 15.8H16.3A0.7 0.7 0 0 1 17 16.5V16.5A0.7 0.7 0 0 1 16.3 17.2H11.2A0.7 0.7 0 0 1 10.5 16.5V16.5A0.7 0.7 0 0 1 11.2 15.8Z" fill="currentColor" fillRule="evenodd" /></>,
  home: <><path d="M12 3.2L20.5 10.4V18.5A2 2 0 0 1 18.5 20.5H5.5A2 2 0 0 1 3.5 18.5V10.4ZM11 14H13A1 1 0 0 1 14 15V19.5A1 1 0 0 1 13 20.5H11A1 1 0 0 1 10 19.5V15A1 1 0 0 1 11 14Z" fill="currentColor" fillRule="evenodd" /></>,
  phone: <><path d="M9.6 3H14.4A2.6 2.6 0 0 1 17 5.6V18.4A2.6 2.6 0 0 1 14.4 21H9.6A2.6 2.6 0 0 1 7 18.4V5.6A2.6 2.6 0 0 1 9.6 3ZM9.8 5.2H14.2A1 1 0 0 1 15.2 6.2V17.8A1 1 0 0 1 14.2 18.8H9.8A1 1 0 0 1 8.8 17.8V6.2A1 1 0 0 1 9.8 5.2Z" fill="currentColor" fillRule="evenodd" /><path d="M9.8 5.2H14.2A1 1 0 0 1 15.2 6.2V17.8A1 1 0 0 1 14.2 18.8H9.8A1 1 0 0 1 8.8 17.8V6.2A1 1 0 0 1 9.8 5.2Z" fill="currentColor" opacity="0.3" /></>,
  tablet: <><path d="M7.1 2.5H16.9A2.6 2.6 0 0 1 19.5 5.1V18.9A2.6 2.6 0 0 1 16.9 21.5H7.1A2.6 2.6 0 0 1 4.5 18.9V5.1A2.6 2.6 0 0 1 7.1 2.5ZM7.5 4.5H16.5A1 1 0 0 1 17.5 5.5V18.5A1 1 0 0 1 16.5 19.5H7.5A1 1 0 0 1 6.5 18.5V5.5A1 1 0 0 1 7.5 4.5Z" fill="currentColor" fillRule="evenodd" /><path d="M7.5 4.5H16.5A1 1 0 0 1 17.5 5.5V18.5A1 1 0 0 1 16.5 19.5H7.5A1 1 0 0 1 6.5 18.5V5.5A1 1 0 0 1 7.5 4.5Z" fill="currentColor" opacity="0.3" /></>,
  faceId: <><path d="M3.5 8V6A2.5 2.5 0 0 1 6 3.5H8M16 3.5H18A2.5 2.5 0 0 1 20.5 6V8M20.5 16V18A2.5 2.5 0 0 1 18 20.5H16M8 20.5H6A2.5 2.5 0 0 1 3.5 18V16" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" opacity="0.5" /><path d="M9 9V10.6M15 9V10.6M12.3 9V13.2H11.3M9 15.8Q12 18.2 15 15.8" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" /></>,
  fingerprint: <><path d="M4.5 16V11.5a7.5 7.5 0 0 1 15 0V13.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" opacity="0.35" /><path d="M8 19.5V11.5a4 4 0 0 1 8 0V17" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" opacity="0.65" /><path d="M12 11.5V20.5" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" /></>,
};

interface FeatureIconProps {
  readonly name: FeatureIconName;
  /** The width and height, in pixels. */
  readonly size?: number;
  readonly className?: string;
}

/** A feature's icon, drawn in the text color, so it follows the theme (text-brand gives the brand teal). */
export function FeatureIcon({ name, size = 24, className }: FeatureIconProps) {
  return (
    <svg aria-hidden width={size} height={size} viewBox="0 0 24 24" fill="none" className={className}>
      {drawings[name]}
    </svg>
  );
}
