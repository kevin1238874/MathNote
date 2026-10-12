import os

# Thư mục xuất file icon
OUTPUT_DIR = "MathNote_Icons"
os.makedirs(OUTPUT_DIR, exist_ok=True)

# Bộ từ điển chứa toàn bộ mã nguồn SVG chuẩn hóa cho MathNote
ICONS = {
    # --- TOOLBAR GROUPS ---
    "group-move.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4.5 4.5L10.8 20L13.2 13.8L19.5 11.4L4.5 4.5Z" fill="#1F2937" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <path d="M13.2 13.8L18.5 19.1" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "group-point.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="8" cy="14" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <path d="M14 14.5L16.5 7.5L19 14.5M14.8 12.3H18.2" stroke="#1F2937" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    "group-line.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="6" y1="18" x2="18" y2="6" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="6" cy="18" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="18" cy="6" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "group-relation.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3.5" y1="15" x2="20.5" y2="15" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="12" y1="3.5" x2="12" y2="20.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M12 11.5H15.5V15" stroke="#DC2626" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round"/>
  <circle cx="12" cy="15" r="2.2" fill="#DC2626" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "group-polygon.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <polygon points="5,18 19,18 12,6" fill="#4F46E5" fill-opacity="0.15" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <circle cx="5" cy="18" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="19" cy="18" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="12" cy="6" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "group-circle.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="11.5" cy="12.5" r="7.5" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="11.5" cy="12.5" r="2" fill="#DC2626" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="19" cy="12.5" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "group-conic.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <ellipse cx="12" cy="12" rx="9" ry="5.5" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="7.5" cy="12" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="16.5" cy="12" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "group-measure.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="5" y1="18" x2="20" y2="18" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="5" y1="18" x2="16" y2="7" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M12 18A7 7 0 0 0 9.9 13.1" stroke="#4F46E5" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="5" cy="18" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "group-transform.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="12" y1="3" x2="12" y2="21" stroke="#9CA3AF" stroke-width="1.5" stroke-dasharray="2.5 2" stroke-linecap="round"/>
  <line x1="5" y1="12" x2="19" y2="12" stroke="#DC2626" stroke-width="1.2" stroke-dasharray="2 2"/>
  <circle cx="5" cy="12" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="19" cy="12" r="2.2" fill="#DC2626" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "group-view.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="12" y1="4" x2="12" y2="20" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="4" y1="12" x2="20" y2="12" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M9.5 6.5L12 4L14.5 6.5M9.5 17.5L12 20L14.5 17.5M6.5 9.5L4 12L6.5 14.5M17.5 9.5L20 12L17.5 14.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    "group-graph.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3.5" y1="18" x2="20.5" y2="18" stroke="#1F2937" stroke-width="1.6" stroke-linecap="round"/>
  <line x1="6" y1="20.5" x2="6" y2="3.5" stroke="#1F2937" stroke-width="1.6" stroke-linecap="round"/>
  <path d="M7 6C9 17 14 17 19 6" stroke="#4F46E5" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "group-math-lab.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M18 5H6.5L12 12L6.5 19H18" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
  <line x1="14" y1="10.5" x2="18" y2="10.5" stroke="#2563EB" stroke-width="1.6" stroke-linecap="round"/>
  <line x1="14" y1="13.5" x2="18" y2="13.5" stroke="#2563EB" stroke-width="1.6" stroke-linecap="round"/>
</svg>''',

    "group-paper.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4.5" y="3.5" width="15" height="17" rx="2" stroke="#1F2937" stroke-width="1.8"/>
  <line x1="8" y1="8" x2="16" y2="8" stroke="#9CA3AF" stroke-width="1.5" stroke-linecap="round"/>
  <line x1="8" y1="12" x2="16" y2="12" stroke="#9CA3AF" stroke-width="1.5" stroke-linecap="round"/>
  <line x1="8" y1="16" x2="13" y2="16" stroke="#9CA3AF" stroke-width="1.5" stroke-linecap="round"/>
</svg>''',

    # --- A. MOVE & INK ---
    "move.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4.5 4.5L10.8 20L13.2 13.8L19.5 11.4L4.5 4.5Z" fill="#1F2937" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <path d="M13.2 13.8L18.5 19.1" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "move-figures.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <polygon points="12,11 20,11 16,5" fill="#4F46E5" fill-opacity="0.15" stroke="#1F2937" stroke-width="1.6" stroke-linejoin="round"/>
  <path d="M3.5 3.5L8.5 16L10.5 11L15.5 9L3.5 3.5Z" fill="#1F2937" stroke="#1F2937" stroke-width="1.6" stroke-linejoin="round"/>
</svg>''',

    "freehand-shape.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 17C5.5 19 8 18 10 16L19 7" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <polygon points="17,5 21,5 21,9" fill="none" stroke="#2563EB" stroke-width="1.8" stroke-linejoin="round"/>
  <circle cx="4" cy="17" r="1.8" fill="#2563EB"/>
</svg>''',

    "pen.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M17.5 3.5L20.5 6.5L9.5 17.5L5.5 18.5L6.5 14.5L17.5 3.5Z" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <line x1="15" y1="6" x2="18" y2="9" stroke="#1F2937" stroke-width="1.5"/>
  <path d="M4 21C6 21 7.5 20 8.5 19" stroke="#2563EB" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "highlighter.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="19" x2="14" y2="19" stroke="#4F46E5" stroke-opacity="0.25" stroke-width="5" stroke-linecap="round"/>
  <path d="M12 4L19 11L14 16L7 9L12 4Z" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <path d="M7 9L4 12V15L7 16" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
</svg>''',

    "ink-eraser.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3.5" y1="19" x2="7.5" y2="19" stroke="#9CA3AF" stroke-width="1.8" stroke-dasharray="2 2" stroke-linecap="round"/>
  <rect x="7" y="6" width="13" height="8" rx="2" transform="rotate(45 7 6)" stroke="#1F2937" stroke-width="1.8"/>
  <line x1="8" y1="16.5" x2="16.5" y2="8" stroke="#1F2937" stroke-width="1.6"/>
</svg>''',

    "ink-select.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="3.5" y="3.5" width="17" height="17" rx="3" stroke="#2563EB" stroke-width="1.5" stroke-dasharray="3 2"/>
  <path d="M7.5 14.5C9 10 11.5 9 13 14C14.5 19 16 11 17 9.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "delete.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="5.5" y1="5.5" x2="18.5" y2="18.5" stroke="#DC2626" stroke-width="2" stroke-linecap="round"/>
  <line x1="18.5" y1="5.5" x2="5.5" y2="18.5" stroke="#DC2626" stroke-width="2" stroke-linecap="round"/>
</svg>''',

    "pan-view.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="12" y1="3.5" x2="12" y2="20.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="3.5" y1="12" x2="20.5" y2="12" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M9.5 6L12 3.5L14.5 6M9.5 18L12 20.5L14.5 18M6 9.5L3.5 12L6 14.5M18 9.5L20.5 12L18 14.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    # --- B. POINT ---
    "point.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="8" cy="14" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <path d="M14 14.5L16.5 7.5L19 14.5M14.8 12.3H18.2" stroke="#1F2937" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    "point-on-object.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3.5" y1="18.5" x2="20.5" y2="5.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="12" cy="12" r="3.2" stroke="#2563EB" stroke-width="1.2"/>
  <circle cx="12" cy="12" r="1.8" fill="#2563EB"/>
</svg>''',

    "attach-detach-point.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="18" x2="21" y2="18" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M12 9V14M10 11L12 9L14 11M10 12L12 14L14 12" stroke="#DC2626" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round"/>
  <circle cx="12" cy="6" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "intersect.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="4" y1="20" x2="20" y2="4" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="4" y1="4" x2="20" y2="20" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="12" cy="12" r="2.4" fill="#DC2626" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "midpoint-centre.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="4" y1="12" x2="20" y2="12" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="4" cy="12" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="20" cy="12" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="12" cy="12" r="2.2" fill="#DC2626" stroke="#FFFFFF" stroke-width="0.8"/>
  <line x1="7.5" y1="9.5" x2="8.5" y2="14.5" stroke="#9CA3AF" stroke-width="1.4" stroke-linecap="round"/>
  <line x1="15.5" y1="9.5" x2="16.5" y2="14.5" stroke="#9CA3AF" stroke-width="1.4" stroke-linecap="round"/>
</svg>''',

    "complex-number.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="17" x2="21" y2="17" stroke="#1F2937" stroke-width="1.6" stroke-linecap="round"/>
  <line x1="7" y1="21" x2="7" y2="3" stroke="#1F2937" stroke-width="1.6" stroke-linecap="round"/>
  <line x1="7" y1="8" x2="16" y2="8" stroke="#9CA3AF" stroke-width="1.2" stroke-dasharray="2 2"/>
  <line x1="16" y1="17" x2="16" y2="8" stroke="#9CA3AF" stroke-width="1.2" stroke-dasharray="2 2"/>
  <circle cx="16" cy="8" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "turning-point.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 18C8 4 16 4 20 18" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="8" y1="7.5" x2="16" y2="7.5" stroke="#9CA3AF" stroke-width="1.2" stroke-dasharray="2 2"/>
  <circle cx="12" cy="7.5" r="2.2" fill="#DC2626" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "roots.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="14" x2="21" y2="14" stroke="#1F2937" stroke-width="1.6" stroke-linecap="round"/>
  <path d="M5 6C7 19 17 19 19 6" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="7.2" cy="14" r="2.2" fill="#DC2626" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="16.8" cy="14" r="2.2" fill="#DC2626" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    # --- C. LINE, SEGMENT & VECTOR ---
    "line.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="20" x2="21" y2="4" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="7.5" cy="16" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="16.5" cy="8" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "segment.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="6" y1="18" x2="18" y2="6" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="6" cy="18" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="18" cy="6" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "segment-fixed-length.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="5" y1="16" x2="19" y2="16" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="5" cy="16" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="19" cy="16" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <path d="M5 10H19M5 8V12M19 8V12" stroke="#DC2626" stroke-width="1.4" stroke-linecap="round"/>
</svg>''',

    "ray.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="5" y1="18" x2="19" y2="6" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="5" cy="18" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <path d="M14.5 5.5H19.5V10.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    "polyline.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 17L9 7L16 16L20 8" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
  <circle cx="4" cy="17" r="1.8" fill="#2563EB"/>
  <circle cx="9" cy="7" r="1.8" fill="#2563EB"/>
  <circle cx="16" cy="16" r="1.8" fill="#2563EB"/>
  <circle cx="20" cy="8" r="1.8" fill="#2563EB"/>
</svg>''',

    "vector.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="5" y1="18" x2="18" y2="6.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="5" cy="18" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <path d="M13 6H19V12" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    "vector-from-point.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="13" x2="11" y2="6" stroke="#9CA3AF" stroke-width="1.3" stroke-dasharray="2 2" stroke-linecap="round"/>
  <line x1="9" y1="19" x2="19" y2="10" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M14.5 9.5H19.5V14.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
  <circle cx="9" cy="19" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    # --- D. QUAN HỆ HÌNH HỌC ---
    "perpendicular-line.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3.5" y1="16" x2="20.5" y2="16" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="12" y1="3.5" x2="12" y2="20.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M12 12.5H15.5V16" stroke="#DC2626" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round"/>
  <circle cx="12" cy="16" r="2.2" fill="#DC2626" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "parallel-line.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3.5" y1="16.5" x2="20.5" y2="7.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="3.5" y1="10.5" x2="20.5" y2="1.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="12" cy="6" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "perpendicular-bisector.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="4" y1="16" x2="20" y2="16" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="4" cy="16" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="20" cy="16" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <line x1="12" y1="3.5" x2="12" y2="20.5" stroke="#DC2626" stroke-width="1.6" stroke-linecap="round"/>
  <path d="M12 13.5H14.5V16" stroke="#DC2626" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    "angle-bisector.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="4" y1="19" x2="20" y2="19" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="4" y1="19" x2="17" y2="6" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="4" y1="19" x2="20" y2="11.5" stroke="#DC2626" stroke-width="1.6" stroke-dasharray="3 2" stroke-linecap="round"/>
  <circle cx="4" cy="19" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "tangent.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="11" cy="13" r="6.5" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="11" cy="13" r="1.8" fill="#2563EB"/>
  <line x1="3.5" y1="6.5" x2="20.5" y2="6.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="11" cy="6.5" r="2.2" fill="#DC2626" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "polar-line.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="9" cy="13" r="5.5" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="19" cy="13" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
  <line x1="19" y1="13" x2="11" y2="7.8" stroke="#9CA3AF" stroke-width="1.2" stroke-dasharray="2 2"/>
  <line x1="19" y1="13" x2="11" y2="18.2" stroke="#9CA3AF" stroke-width="1.2" stroke-dasharray="2 2"/>
  <line x1="11" y1="4" x2="11" y2="22" stroke="#DC2626" stroke-width="1.6" stroke-linecap="round"/>
</svg>''',

    "best-fit-line.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3.5" y1="19.5" x2="20.5" y2="5.5" stroke="#DC2626" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="5" cy="16" r="1.8" fill="#2563EB"/>
  <circle cx="8" cy="17" r="1.8" fill="#2563EB"/>
  <circle cx="11" cy="11" r="1.8" fill="#2563EB"/>
  <circle cx="15" cy="12" r="1.8" fill="#2563EB"/>
  <circle cx="18" cy="7" r="1.8" fill="#2563EB"/>
</svg>''',

    "locus.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 16C8 6 14 20 18 10" stroke="#DC2626" stroke-width="1.8" stroke-dasharray="3 2" stroke-linecap="round"/>
  <circle cx="18" cy="10" r="2.2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    # --- E. POLYGON ---
    "polygon.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <polygon points="4,18 20,18 17,6 8,8" fill="#4F46E5" fill-opacity="0.15" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <circle cx="4" cy="18" r="2" fill="#2563EB"/><circle cx="20" cy="18" r="2" fill="#2563EB"/><circle cx="17" cy="6" r="2" fill="#2563EB"/><circle cx="8" cy="8" r="2" fill="#2563EB"/>
</svg>''',

    "regular-polygon.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <polygon points="12,4 19.5,9.5 16.5,18 7.5,18 4.5,9.5" fill="#4F46E5" fill-opacity="0.15" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <circle cx="12" cy="4" r="1.8" fill="#2563EB"/><circle cx="19.5" cy="9.5" r="1.8" fill="#2563EB"/><circle cx="16.5" cy="18" r="1.8" fill="#2563EB"/><circle cx="7.5" cy="18" r="1.8" fill="#2563EB"/><circle cx="4.5" cy="9.5" r="1.8" fill="#2563EB"/>
</svg>''',

    "rigid-polygon.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <polygon points="4,18 19,18 11.5,6" fill="#4F46E5" fill-opacity="0.15" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <circle cx="4" cy="18" r="2" fill="#4F46E5"/><circle cx="19" cy="18" r="2" fill="#4F46E5"/><circle cx="11.5" cy="6" r="2" fill="#4F46E5"/>
  <rect x="10" y="13" width="3" height="3" fill="#1F2937"/>
</svg>''',

    "triangle.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <polygon points="5,19 19,19 12,5" fill="#4F46E5" fill-opacity="0.15" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <circle cx="5" cy="19" r="2" fill="#2563EB"/><circle cx="19" cy="19" r="2" fill="#2563EB"/><circle cx="12" cy="5" r="2" fill="#2563EB"/>
</svg>''',

    "rectangle.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4" y="6" width="16" height="12" rx="0.5" fill="#4F46E5" fill-opacity="0.15" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="4" cy="6" r="1.8" fill="#2563EB"/><circle cx="20" cy="6" r="1.8" fill="#2563EB"/><circle cx="20" cy="18" r="1.8" fill="#2563EB"/><circle cx="4" cy="18" r="1.8" fill="#2563EB"/>
</svg>''',

    "square.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="5" y="5" width="14" height="14" fill="#4F46E5" fill-opacity="0.15" stroke="#1F2937" stroke-width="1.8"/>
  <path d="M5 8H8V5" stroke="#DC2626" stroke-width="1.2"/>
  <circle cx="5" cy="5" r="1.8" fill="#2563EB"/><circle cx="19" cy="5" r="1.8" fill="#2563EB"/><circle cx="19" cy="19" r="1.8" fill="#2563EB"/><circle cx="5" cy="19" r="1.8" fill="#2563EB"/>
</svg>''',

    # --- F. CIRCLE, ARC & SECTOR ---
    "circle-center-point.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="12" cy="12" r="8" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="12" cy="12" r="2" fill="#DC2626" stroke="#FFFFFF" stroke-width="0.8"/>
  <circle cx="20" cy="12" r="2" fill="#2563EB" stroke="#FFFFFF" stroke-width="0.8"/>
</svg>''',

    "circle-center-radius.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="12" cy="12" r="8" stroke="#1F2937" stroke-width="1.8"/>
  <line x1="12" y1="12" x2="20" y2="12" stroke="#DC2626" stroke-width="1.5"/>
  <circle cx="12" cy="12" r="2" fill="#DC2626"/>
</svg>''',

    "compass.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M12 4L7 19M12 4L17 19" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="9" y1="14" x2="15" y2="14" stroke="#DC2626" stroke-width="1.5"/>
  <circle cx="12" cy="4" r="2" fill="#1F2937"/>
</svg>''',

    "circle-three-points.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="12" cy="12" r="8" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="4" cy="12" r="2" fill="#2563EB"/><circle cx="16" cy="5.1" r="2" fill="#2563EB"/><circle cx="17.6" cy="17.6" r="2" fill="#2563EB"/>
</svg>''',

    "semicircle.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 16A8 8 0 0 1 20 16Z" fill="#4F46E5" fill-opacity="0.15" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <circle cx="4" cy="16" r="2" fill="#2563EB"/><circle cx="20" cy="16" r="2" fill="#2563EB"/>
</svg>''',

    "circular-arc.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M19 12A7 7 0 0 0 12 5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="12" cy="12" r="2" fill="#DC2626"/>
  <circle cx="12" cy="5" r="2" fill="#2563EB"/><circle cx="19" cy="12" r="2" fill="#2563EB"/>
</svg>''',

    "circumcircular-arc.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M5 16A9 9 0 0 1 19 8" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="5" cy="16" r="2" fill="#2563EB"/><circle cx="11" cy="9.2" r="2" fill="#2563EB"/><circle cx="19" cy="8" r="2" fill="#2563EB"/>
</svg>''',

    "circular-sector.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M12 14L19 14A7 7 0 0 0 12 7Z" fill="#4F46E5" fill-opacity="0.15" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <circle cx="12" cy="14" r="2" fill="#DC2626"/>
</svg>''',

    "circumcircular-sector.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M7 16L12 12L17 16A8 8 0 0 1 7 16Z" fill="#4F46E5" fill-opacity="0.15" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <circle cx="7" cy="16" r="1.8" fill="#2563EB"/><circle cx="12" cy="12" r="1.8" fill="#DC2626"/><circle cx="17" cy="16" r="1.8" fill="#2563EB"/>
</svg>''',

    # --- G. CONIC ---
    "ellipse.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <ellipse cx="12" cy="12" rx="9" ry="5.5" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="7.5" cy="12" r="2" fill="#2563EB"/><circle cx="16.5" cy="12" r="2" fill="#2563EB"/>
</svg>''',

    "hyperbola.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M5 4C8 8 8 16 5 20M19 4C16 8 16 16 19 20" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="7.3" cy="12" r="1.8" fill="#2563EB"/><circle cx="16.7" cy="12" r="1.8" fill="#2563EB"/>
</svg>''',

    "parabola.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M5 7C7 19 17 19 19 7" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="4" y1="20" x2="20" y2="20" stroke="#9CA3AF" stroke-width="1.4" stroke-dasharray="2.5 2"/>
  <circle cx="12" cy="11.5" r="2" fill="#DC2626"/>
</svg>''',

    "conic-five-points.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <ellipse cx="12" cy="12" rx="8.5" ry="5.5" stroke="#1F2937" stroke-width="1.6" stroke-dasharray="2.5 2"/>
  <circle cx="4" cy="13" r="1.8" fill="#2563EB"/><circle cx="7" cy="7.5" r="1.8" fill="#2563EB"/><circle cx="15" cy="6.8" r="1.8" fill="#2563EB"/><circle cx="20" cy="13" r="1.8" fill="#2563EB"/><circle cx="12" cy="17.5" r="1.8" fill="#2563EB"/>
</svg>''',

    # --- H. ĐO LƯỜNG ---
    "angle.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="5" y1="18" x2="20" y2="18" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="5" y1="18" x2="16" y2="7" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M12 18A7 7 0 0 0 9.9 13.1" stroke="#4F46E5" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="5" cy="18" r="2" fill="#2563EB"/>
</svg>''',

    "angle-given-size.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="5" y1="18" x2="19" y2="18" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <line x1="5" y1="18" x2="16" y2="7" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M12 18A7 7 0 0 0 9.9 13.1" stroke="#4F46E5" stroke-width="1.8"/>
  <circle cx="14" cy="12" r="1.5" stroke="#DC2626" stroke-width="1"/>
</svg>''',

    "distance-length.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="4" cy="12" r="2" fill="#2563EB"/><circle cx="20" cy="12" r="2" fill="#2563EB"/>
  <line x1="6.5" y1="12" x2="17.5" y2="12" stroke="#DC2626" stroke-width="1.6"/>
  <path d="M9 10L6.5 12L9 14M15 10L17.5 12L15 14" stroke="#DC2626" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    "area.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <polygon points="5,19 19,19 17,7 7,7" fill="#4F46E5" fill-opacity="0.3" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
</svg>''',

    "perimeter.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <polygon points="5,19 19,19 17,7 7,7" fill="none" stroke="#DC2626" stroke-width="2.2" stroke-linejoin="round"/>
  <circle cx="5" cy="19" r="1.8" fill="#1F2937"/><circle cx="19" cy="19" r="1.8" fill="#1F2937"/><circle cx="17" cy="7" r="1.8" fill="#1F2937"/><circle cx="7" cy="7" r="1.8" fill="#1F2937"/>
</svg>''',

    "slope.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="4" y1="20" x2="20" y2="6" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M10 14.8H16V9.5" fill="none" stroke="#DC2626" stroke-width="1.6" stroke-linejoin="round"/>
</svg>''',

    "radius.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="12" cy="12" r="8" stroke="#9CA3AF" stroke-width="1.5"/>
  <line x1="12" y1="12" x2="20" y2="12" stroke="#DC2626" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="12" cy="12" r="2" fill="#DC2626"/><circle cx="20" cy="12" r="2" fill="#2563EB"/>
</svg>''',

    "circumference.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="12" cy="12" r="8" stroke="#DC2626" stroke-width="2.4"/>
  <circle cx="12" cy="12" r="1.8" fill="#1F2937"/>
</svg>''',

    # --- I. TRANSFORM ---
    "reflect-line.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="12" y1="3" x2="12" y2="21" stroke="#1F2937" stroke-width="1.5" stroke-dasharray="2.5 2"/>
  <polygon points="5,15 9,15 7,9" fill="#2563EB" fill-opacity="0.2" stroke="#2563EB" stroke-width="1.6"/>
  <polygon points="19,15 15,15 17,9" fill="#DC2626" fill-opacity="0.2" stroke="#DC2626" stroke-width="1.6"/>
</svg>''',

    "reflect-point.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="5" y1="17" x2="19" y2="7" stroke="#9CA3AF" stroke-width="1.2" stroke-dasharray="2 2"/>
  <circle cx="12" cy="12" r="2" fill="#1F2937"/>
  <circle cx="5" cy="17" r="2.2" fill="#2563EB"/><circle cx="19" cy="7" r="2.2" fill="#DC2626"/>
</svg>''',

    "reflect-circle.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="10" cy="12" r="6" stroke="#1F2937" stroke-width="1.6"/>
  <circle cx="13" cy="12" r="2" fill="#2563EB"/><circle cx="19" cy="12" r="2" fill="#DC2626"/>
</svg>''',

    "rotate-point.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="8" cy="16" r="2" fill="#1F2937"/>
  <path d="M16 8A8 8 0 0 1 18 16" stroke="#4F46E5" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M15 16H18.5V12.5" stroke="#4F46E5" stroke-width="1.6" stroke-linejoin="round"/>
</svg>''',

    "translate-vector.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4" y="12" width="6" height="6" stroke="#9CA3AF" stroke-width="1.5" stroke-dasharray="2 2"/>
  <rect x="14" y="6" width="6" height="6" stroke="#1F2937" stroke-width="1.6"/>
  <line x1="10" y1="12" x2="14" y2="9" stroke="#DC2626" stroke-width="1.6"/>
  <path d="M12.5 8L14.5 9L13.5 11" stroke="#DC2626" stroke-width="1.5" stroke-linejoin="round"/>
</svg>''',

    "dilate-point.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="4" cy="19" r="1.8" fill="#1F2937"/>
  <polygon points="8,17 11,17 9.5,13" stroke="#2563EB" stroke-width="1.4"/>
  <polygon points="13,15 19,15 16,7" fill="#4F46E5" fill-opacity="0.15" stroke="#4F46E5" stroke-width="1.8"/>
  <line x1="4" y1="19" x2="16" y2="7" stroke="#9CA3AF" stroke-width="1.2" stroke-dasharray="2 2"/>
</svg>''',

    # --- J. VIEW & MANAGEMENT ---
    "zoom-in.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="11" cy="11" r="6.5" stroke="#1F2937" stroke-width="1.8"/>
  <line x1="16" y1="16" x2="20.5" y2="20.5" stroke="#1F2937" stroke-width="2" stroke-linecap="round"/>
  <line x1="8.5" y1="11" x2="13.5" y2="11" stroke="#2563EB" stroke-width="1.6" stroke-linecap="round"/>
  <line x1="11" y1="8.5" x2="11" y2="13.5" stroke="#2563EB" stroke-width="1.6" stroke-linecap="round"/>
</svg>''',

    "zoom-out.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="11" cy="11" r="6.5" stroke="#1F2937" stroke-width="1.8"/>
  <line x1="16" y1="16" x2="20.5" y2="20.5" stroke="#1F2937" stroke-width="2" stroke-linecap="round"/>
  <line x1="8.5" y1="11" x2="13.5" y2="11" stroke="#2563EB" stroke-width="1.6" stroke-linecap="round"/>
</svg>''',

    "show-hide-object.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="7" cy="12" r="3" fill="#2563EB"/>
  <circle cx="17" cy="12" r="3" stroke="#9CA3AF" stroke-width="1.5" stroke-dasharray="2 2"/>
</svg>''',

    "show-hide-label.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4" y="6" width="7" height="12" rx="1" fill="#4F46E5" fill-opacity="0.2" stroke="#1F2937" stroke-width="1.6"/>
  <rect x="13" y="6" width="7" height="12" rx="1" stroke="#9CA3AF" stroke-width="1.4" stroke-dasharray="2 2"/>
</svg>''',

    "copy-visual-style.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M5 19H10L17 7L13 4L6 15L5 19Z" stroke="#1F2937" stroke-width="1.8" stroke-linejoin="round"/>
  <path d="M13 19C15 19 19 17 19 14" stroke="#4F46E5" stroke-width="2" stroke-linecap="round"/>
</svg>''',

    "construction-steps.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="5" cy="7" r="1.8" fill="#2563EB"/><line x1="9" y1="7" x2="19" y2="7" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="5" cy="12" r="1.8" fill="#2563EB"/><line x1="9" y1="12" x2="19" y2="12" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="5" cy="17" r="1.8" fill="#2563EB"/><line x1="9" y1="17" x2="15" y2="17" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "lock.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="6" y="10" width="12" height="10" rx="2" stroke="#1F2937" stroke-width="1.8"/>
  <path d="M8.5 10V6.5A3.5 3.5 0 0 1 15.5 6.5V10" stroke="#1F2937" stroke-width="1.8"/>
</svg>''',

    "unlock.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="6" y="10" width="12" height="10" rx="2" stroke="#1F2937" stroke-width="1.8"/>
  <path d="M8.5 10V6.5A3.5 3.5 0 0 1 15.5 6.5" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "trace.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="18" cy="7" r="2.2" fill="#2563EB"/>
  <circle cx="14" cy="11" r="1.5" fill="#9CA3AF"/>
  <circle cx="10" cy="15" r="1.2" fill="#9CA3AF"/>
  <circle cx="6" cy="18" r="0.9" fill="#9CA3AF"/>
</svg>''',

    "animate-point.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 16C9 16 15 8 20 8" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="12" cy="12" r="2.2" fill="#2563EB"/>
  <path d="M14 9.5L16.5 11.5L14 13.5" stroke="#DC2626" stroke-width="1.5" stroke-linejoin="round"/>
</svg>''',

    "group.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4" y="4" width="16" height="16" rx="2" stroke="#2563EB" stroke-width="1.5" stroke-dasharray="3 2"/>
  <circle cx="8.5" cy="8.5" r="2" fill="#1F2937"/><circle cx="15.5" cy="15.5" r="2" fill="#1F2937"/>
</svg>''',

    "ungroup.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M8 4H4V8M16 4H20V8M4 16V20H8M20 16V20H16" stroke="#9CA3AF" stroke-width="1.6" stroke-linecap="round"/>
  <circle cx="8" cy="8" r="1.8" fill="#DC2626"/><circle cx="16" cy="16" r="1.8" fill="#DC2626"/>
</svg>''',

    "duplicate.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="7" y="7" width="12" height="12" rx="2" stroke="#1F2937" stroke-width="1.8"/>
  <path d="M5 15H4A1 1 0 0 1 3 14V4A1 1 0 0 1 4 3H14A1 1 0 0 1 15 4V5" stroke="#9CA3AF" stroke-width="1.6"/>
</svg>''',

    "bring-front.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4" y="4" width="9" height="9" rx="1" stroke="#9CA3AF" stroke-width="1.4" stroke-dasharray="2 2"/>
  <rect x="9" y="9" width="11" height="11" rx="1" fill="#FFFFFF" stroke="#1F2937" stroke-width="1.8"/>
</svg>''',

    "send-back.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4" y="4" width="11" height="11" rx="1" fill="#4F46E5" fill-opacity="0.15" stroke="#1F2937" stroke-width="1.8"/>
  <rect x="11" y="11" width="9" height="9" rx="1" stroke="#9CA3AF" stroke-width="1.4" stroke-dasharray="2 2"/>
</svg>''',

    # --- K. GRAPH WORKSPACE ---
    "graph-insert.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="4" y1="18" x2="16" y2="18" stroke="#1F2937" stroke-width="1.5"/><line x1="6" y1="20" x2="6" y2="6" stroke="#1F2937" stroke-width="1.5"/>
  <path d="M6 15C8 10 12 10 15 5" stroke="#4F46E5" stroke-width="1.6"/>
  <path d="M19 8V14M16 11H22" stroke="#2563EB" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "graph-edit.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="18" x2="14" y2="18" stroke="#1F2937" stroke-width="1.5"/><line x1="5" y1="20" x2="5" y2="8" stroke="#1F2937" stroke-width="1.5"/>
  <path d="M5 14C8 10 10 12 13 8" stroke="#4F46E5" stroke-width="1.6"/>
  <path d="M17 4L20 7L14 13L11 14L12 11L17 4Z" stroke="#2563EB" stroke-width="1.5" stroke-linejoin="round"/>
</svg>''',

    "graph-export-png.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4" y="4" width="16" height="16" rx="2" stroke="#1F2937" stroke-width="1.8"/>
  <path d="M12 8V15M9 12L12 15L15 12" stroke="#2563EB" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    "graph-export-svg.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4" y="4" width="16" height="16" rx="2" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="4" cy="4" r="1.5" fill="#2563EB"/><circle cx="20" cy="4" r="1.5" fill="#2563EB"/><circle cx="20" cy="20" r="1.5" fill="#2563EB"/><circle cx="4" cy="20" r="1.5" fill="#2563EB"/>
</svg>''',

    "graph-delete.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="18" x2="16" y2="18" stroke="#1F2937" stroke-width="1.5"/><line x1="5" y1="20" x2="5" y2="8" stroke="#1F2937" stroke-width="1.5"/>
  <path d="M5 14C7 8 11 11 15 6" stroke="#9CA3AF" stroke-width="1.5"/>
  <path d="M16 16L21 21M21 16L16 21" stroke="#DC2626" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "graph-roots.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="14" x2="21" y2="14" stroke="#1F2937" stroke-width="1.6"/>
  <path d="M4 6C7 19 17 19 20 6" stroke="#4F46E5" stroke-width="1.8"/>
  <circle cx="6.8" cy="14" r="2.2" fill="#DC2626"/><circle cx="17.2" cy="14" r="2.2" fill="#DC2626"/>
</svg>''',

    "graph-extrema.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 17C8 5 16 5 20 17" stroke="#4F46E5" stroke-width="1.8"/>
  <circle cx="12" cy="8" r="2.2" fill="#DC2626"/>
</svg>''',

    "graph-intersections.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 17C8 6 16 6 20 17" stroke="#4F46E5" stroke-width="1.6"/>
  <line x1="4" y1="12" x2="20" y2="12" stroke="#1F2937" stroke-width="1.6"/>
  <circle cx="7.2" cy="12" r="2" fill="#DC2626"/><circle cx="16.8" cy="12" r="2" fill="#DC2626"/>
</svg>''',

    "graph-derivative.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 18C10 18 14 10 20 6" stroke="#4F46E5" stroke-width="1.8"/>
  <line x1="6" y1="19" x2="18" y2="9" stroke="#DC2626" stroke-width="1.6"/>
  <circle cx="12" cy="14" r="2" fill="#DC2626"/>
</svg>''',

    "graph-integral.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M6 18V12C8 9 12 9 16 11V18Z" fill="#4F46E5" fill-opacity="0.25"/>
  <line x1="3" y1="18" x2="21" y2="18" stroke="#1F2937" stroke-width="1.6"/>
  <path d="M4 14C8 7 14 9 20 8" stroke="#4F46E5" stroke-width="1.8"/>
</svg>''',

    "graph-inflection.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 18C8 18 10 6 14 6C17 6 18 12 20 12" stroke="#4F46E5" stroke-width="1.8"/>
  <circle cx="12" cy="10" r="2.2" fill="#DC2626"/>
</svg>''',

    "graph-asymptote.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="12" y1="3" x2="12" y2="21" stroke="#DC2626" stroke-width="1.5" stroke-dasharray="3 2"/>
  <path d="M4 19C9 19 11 14 11 5M13 20C13 10 15 5 20 5" stroke="#4F46E5" stroke-width="1.8"/>
</svg>''',

    "graph-value-table.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M3 16C5 12 7 12 9 8" stroke="#4F46E5" stroke-width="1.6"/>
  <rect x="12" y="4" width="9" height="16" rx="1.5" stroke="#1F2937" stroke-width="1.6"/>
  <line x1="12" y1="9" x2="21" y2="9" stroke="#1F2937" stroke-width="1.4"/>
  <line x1="16.5" y1="4" x2="16.5" y2="20" stroke="#1F2937" stroke-width="1.4"/>
</svg>''',

    "graph-fit-view.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 8V4H8M16 4H20V8M4 16V20H8M20 16V20H16" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <circle cx="12" cy="12" r="3" stroke="#2563EB" stroke-width="1.6"/>
</svg>''',

    "graph-reset-view.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="18" x2="18" y2="18" stroke="#1F2937" stroke-width="1.5"/><line x1="6" y1="21" x2="6" y2="6" stroke="#1F2937" stroke-width="1.5"/>
  <path d="M19 9A5 5 0 1 0 16 13.5" stroke="#2563EB" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M19 6V9H16" stroke="#2563EB" stroke-width="1.8" stroke-linejoin="round"/>
</svg>''',

    # --- L. MATH LAB ---
    "cas.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M17 5H7L12 12L7 19H17" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
  <line x1="13.5" y1="10.5" x2="18" y2="10.5" stroke="#2563EB" stroke-width="1.6" stroke-linecap="round"/>
  <line x1="13.5" y1="13.5" x2="18" y2="13.5" stroke="#2563EB" stroke-width="1.6" stroke-linecap="round"/>
</svg>''',

    "three-d.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="12" y1="12" x2="12" y2="3.5" stroke="#1F2937" stroke-width="1.6" stroke-linecap="round"/>
  <line x1="12" y1="12" x2="20" y2="17" stroke="#1F2937" stroke-width="1.6" stroke-linecap="round"/>
  <line x1="12" y1="12" x2="4" y2="17" stroke="#1F2937" stroke-width="1.6" stroke-linecap="round"/>
  <path d="M12 3.5L20 8L20 17L12 21.5L4 17L4 8L12 3.5Z" stroke="#4F46E5" stroke-width="1.6" stroke-linejoin="round"/>
</svg>''',

    "statistics.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="20" x2="21" y2="20" stroke="#1F2937" stroke-width="1.6"/>
  <rect x="5" y="12" width="3.5" height="8" fill="#4F46E5" fill-opacity="0.2" stroke="#1F2937" stroke-width="1.6"/>
  <rect x="10.5" y="7" width="3.5" height="13" fill="#4F46E5" fill-opacity="0.2" stroke="#1F2937" stroke-width="1.6"/>
  <rect x="16" y="10" width="3.5" height="10" fill="#4F46E5" fill-opacity="0.2" stroke="#1F2937" stroke-width="1.6"/>
  <path d="M6 10L12 5L18 8" stroke="#DC2626" stroke-width="1.6" stroke-linecap="round"/>
</svg>''',

    "matrix.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M6 5H4V19H6M18 5H20V19H18" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="8.5" cy="9" r="1.5" fill="#2563EB"/><circle cx="15.5" cy="9" r="1.5" fill="#2563EB"/>
  <circle cx="8.5" cy="15" r="1.5" fill="#2563EB"/><circle cx="15.5" cy="15" r="1.5" fill="#2563EB"/>
</svg>''',

    "vector-operation.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="4" y1="18" x2="12" y2="18" stroke="#1F2937" stroke-width="1.6"/>
  <line x1="12" y1="18" x2="12" y2="10" stroke="#1F2937" stroke-width="1.6"/>
  <line x1="4" y1="18" x2="12" y2="10" stroke="#DC2626" stroke-width="1.8"/>
  <path d="M10 10H12V12" stroke="#DC2626" stroke-width="1.8"/>
</svg>''',

    "normal-distribution.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="19" x2="21" y2="19" stroke="#1F2937" stroke-width="1.6"/>
  <path d="M4 19C8 19 9.5 6 12 6C14.5 6 16 19 20 19" stroke="#4F46E5" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "binomial-distribution.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="19" x2="21" y2="19" stroke="#1F2937" stroke-width="1.6"/>
  <rect x="5" y="15" width="2" height="4" fill="#2563EB"/>
  <rect x="8.5" y="11" width="2" height="8" fill="#2563EB"/>
  <rect x="12" y="8" width="2" height="11" fill="#2563EB"/>
  <rect x="15.5" y="11" width="2" height="8" fill="#2563EB"/>
  <rect x="19" y="15" width="2" height="4" fill="#2563EB"/>
</svg>''',

    "box-plot.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="3" y1="12" x2="8" y2="12" stroke="#1F2937" stroke-width="1.6"/>
  <line x1="3" y1="9" x2="3" y2="15" stroke="#1F2937" stroke-width="1.6"/>
  <rect x="8" y="7" width="8" height="10" stroke="#1F2937" stroke-width="1.6" fill="#4F46E5" fill-opacity="0.15"/>
  <line x1="12" y1="7" x2="12" y2="17" stroke="#DC2626" stroke-width="1.6"/>
  <line x1="16" y1="12" x2="21" y2="12" stroke="#1F2937" stroke-width="1.6"/>
  <line x1="21" y1="9" x2="21" y2="15" stroke="#1F2937" stroke-width="1.6"/>
</svg>''',

    "scatter-regression.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="5" cy="17" r="1.5" fill="#2563EB"/><circle cx="9" cy="13" r="1.5" fill="#2563EB"/><circle cx="14" cy="12" r="1.5" fill="#2563EB"/><circle cx="18" cy="7" r="1.5" fill="#2563EB"/>
  <line x1="4" y1="18" x2="20" y2="6" stroke="#DC2626" stroke-width="1.6" stroke-linecap="round"/>
</svg>''',

    # --- M. PAPER & CANVAS ---
    "paper.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="5" y="3.5" width="14" height="17" rx="2" stroke="#1F2937" stroke-width="1.8"/>
</svg>''',

    "paper-plain.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="5" y="3.5" width="14" height="17" rx="2" fill="#FFFFFF" stroke="#1F2937" stroke-width="1.8"/>
</svg>''',

    "paper-ruled.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="5" y="3.5" width="14" height="17" rx="2" stroke="#1F2937" stroke-width="1.8"/>
  <line x1="8" y1="8" x2="16" y2="8" stroke="#9CA3AF" stroke-width="1.4"/>
  <line x1="8" y1="12" x2="16" y2="12" stroke="#9CA3AF" stroke-width="1.4"/>
  <line x1="8" y1="16" x2="16" y2="16" stroke="#9CA3AF" stroke-width="1.4"/>
</svg>''',

    "paper-grid.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="5" y="3.5" width="14" height="17" rx="2" stroke="#1F2937" stroke-width="1.8"/>
  <line x1="5" y1="9" x2="19" y2="9" stroke="#9CA3AF" stroke-width="1.2"/>
  <line x1="5" y1="15" x2="19" y2="15" stroke="#9CA3AF" stroke-width="1.2"/>
  <line x1="9.5" y1="3.5" x2="9.5" y2="20.5" stroke="#9CA3AF" stroke-width="1.2"/>
  <line x1="14.5" y1="3.5" x2="14.5" y2="20.5" stroke="#9CA3AF" stroke-width="1.2"/>
</svg>''',

    "paper-dotted.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="5" y="3.5" width="14" height="17" rx="2" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="9" cy="8" r="0.9" fill="#9CA3AF"/><circle cx="15" cy="8" r="0.9" fill="#9CA3AF"/>
  <circle cx="9" cy="12" r="0.9" fill="#9CA3AF"/><circle cx="15" cy="12" r="0.9" fill="#9CA3AF"/>
  <circle cx="9" cy="16" r="0.9" fill="#9CA3AF"/><circle cx="15" cy="16" r="0.9" fill="#9CA3AF"/>
</svg>''',

    "paper-dark.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="5" y="3.5" width="14" height="17" rx="2" fill="#1F2937" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="9" cy="8" r="0.9" fill="#9CA3AF"/><circle cx="15" cy="8" r="0.9" fill="#9CA3AF"/>
  <circle cx="9" cy="12" r="0.9" fill="#9CA3AF"/><circle cx="15" cy="12" r="0.9" fill="#9CA3AF"/>
  <circle cx="9" cy="16" r="0.9" fill="#9CA3AF"/><circle cx="15" cy="16" r="0.9" fill="#9CA3AF"/>
</svg>''',

    "page-insert.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4" y="3.5" width="12" height="16" rx="2" stroke="#1F2937" stroke-width="1.6"/>
  <path d="M18 12V18M15 15H21" stroke="#2563EB" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "page-delete.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4" y="3.5" width="12" height="16" rx="2" stroke="#1F2937" stroke-width="1.6"/>
  <path d="M15 14L20 19M20 14L15 19" stroke="#DC2626" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "page-up.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="5" y="3.5" width="14" height="17" rx="2" stroke="#1F2937" stroke-width="1.6"/>
  <path d="M12 15V9M9 12L12 9L15 12" stroke="#2563EB" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    "page-down.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="5" y="3.5" width="14" height="17" rx="2" stroke="#1F2937" stroke-width="1.6"/>
  <path d="M12 9V15M9 12L12 15L15 12" stroke="#2563EB" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    # --- N. FILE & THAO TÁC CHUNG ---
    "new-notebook.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="5" y="4" width="13" height="16" rx="2" stroke="#1F2937" stroke-width="1.8"/>
  <line x1="8" y1="4" x2="8" y2="20" stroke="#1F2937" stroke-width="1.5"/>
  <path d="M18 10V16M15 13H21" stroke="#2563EB" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "save.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M5 4H16L19 7V19C19 19.6 18.6 20 18 20H5C4.4 20 4 19.6 4 19V5C4 4.4 4.4 4 5 4Z" stroke="#1F2937" stroke-width="1.8"/>
  <rect x="8" y="4" width="7" height="5" fill="#1F2937"/>
  <rect x="7" y="13" width="9" height="7" stroke="#1F2937" stroke-width="1.5"/>
</svg>''',

    "import.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 14V19C4 19.6 4.4 20 5 20H19C19.6 20 20 19.6 20 19V14" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M12 4V14M8 10L12 14L16 10" stroke="#2563EB" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    "export-note.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M4 14V19C4 19.6 4.4 20 5 20H19C19.6 20 20 19.6 20 19V14" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
  <path d="M12 14V4M8 8L12 4L16 8" stroke="#2563EB" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
</svg>''',

    "export-pdf.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M5 4H14L19 9V19C19 19.6 18.6 20 18 20H5C4.4 20 4 19.6 4 19V5C4 4.4 4.4 4 5 4Z" stroke="#1F2937" stroke-width="1.8"/>
  <path d="M8 15C10 12 12 12 15 15" stroke="#DC2626" stroke-width="1.6" stroke-linecap="round"/>
</svg>''',

    "export-page-png.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4" y="5" width="16" height="14" rx="2" stroke="#1F2937" stroke-width="1.8"/>
  <circle cx="8" cy="9" r="1.5" fill="#2563EB"/>
  <path d="M4 16L9 11L14 16" stroke="#1F2937" stroke-width="1.6"/>
</svg>''',

    "undo.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M9 7L4 12L9 17" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
  <path d="M4 12H14C17.3 12 20 14.7 20 18" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "redo.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <path d="M15 7L20 12L15 17" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>
  <path d="M20 12H10C6.7 12 4 14.7 4 18" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "sidebar.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="4" y="4" width="16" height="16" rx="2" stroke="#1F2937" stroke-width="1.8"/>
  <line x1="9" y1="4" x2="9" y2="20" stroke="#1F2937" stroke-width="1.8"/>
</svg>''',

    "menu.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="4" y1="6" x2="20" y2="6" stroke="#1F2937" stroke-width="2" stroke-linecap="round"/>
  <line x1="4" y1="12" x2="20" y2="12" stroke="#2563EB" stroke-width="2" stroke-linecap="round"/>
  <line x1="4" y1="18" x2="20" y2="18" stroke="#1F2937" stroke-width="2" stroke-linecap="round"/>
</svg>''',

    "settings.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="12" cy="12" r="3" stroke="#1F2937" stroke-width="1.8"/>
  <path d="M12 2V4M12 20V22M2 12H4M20 12H22M4.9 4.9L6.3 6.3M17.7 17.7L19.1 19.1M4.9 19.1L6.3 17.7M17.7 6.3L19.1 4.9" stroke="#1F2937" stroke-width="1.8" stroke-linecap="round"/>
</svg>''',

    "more.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <circle cx="6" cy="12" r="1.6" fill="#1F2937"/>
  <circle cx="12" cy="12" r="1.6" fill="#1F2937"/>
  <circle cx="18" cy="12" r="1.6" fill="#1F2937"/>
</svg>''',

    "close.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="5" y1="5" x2="19" y2="19" stroke="#1F2937" stroke-width="2" stroke-linecap="round"/>
  <line x1="19" y1="5" x2="5" y2="19" stroke="#1F2937" stroke-width="2" stroke-linecap="round"/>
</svg>''',

    "minimize.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <line x1="5" y1="12" x2="19" y2="12" stroke="#1F2937" stroke-width="2" stroke-linecap="round"/>
</svg>''',

    "maximize.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="5" y="5" width="14" height="14" rx="1.5" stroke="#1F2937" stroke-width="1.8"/>
</svg>''',

    "restore.svg": '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none">
  <rect x="5" y="9" width="10" height="10" rx="1" stroke="#1F2937" stroke-width="1.6"/>
  <path d="M9 5H18C18.6 5 19 5.4 19 6V15" stroke="#1F2937" stroke-width="1.6"/>
</svg>'''
}

# Tiến hành ghi tất cả các file ra ổ đĩa
for filename, content in ICONS.items():
    filepath = os.path.join(OUTPUT_DIR, filename)
    with open(filepath, "w", encoding="utf-8") as f:
        f.write(content.strip() + "\n")

print(f"-> Hoàn tất xuất {len(ICONS)} icon SVG vào thư mục '{OUTPUT_DIR}'!")