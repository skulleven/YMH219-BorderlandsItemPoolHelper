import os
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import matplotlib.patches as patches
from matplotlib.patches import FancyBboxPatch, FancyArrowPatch, Ellipse

OUT_DIR = os.path.join("docs", "diagrams")
os.makedirs(OUT_DIR, exist_ok=True)

plt.rcParams["font.family"] = "DejaVu Sans"
plt.rcParams["axes.unicode_minus"] = False

NAVY = "#1B365D"
TEAL = "#2B6CB0"
CYAN = "#2C7A99"
LIGHT_BG = "#F4F8FB"
BOX_BG = "#FFFFFF"
ACCENT = "#D97706"
GOLD = "#E08E00"
GREEN = "#276749"
PURPLE = "#5B3FA6"
RED = "#B91C1C"
GRAY = "#374151"


def draw_box(ax, x, y, w, h, title, lines=None, header_color=NAVY, bg=BOX_BG,
             title_size=11.0, body_size=9.6, header_ratio=0.28):
    box = FancyBboxPatch(
        (x, y), w, h,
        boxstyle="round,pad=0.02,rounding_size=0.09",
        linewidth=1.5, edgecolor=header_color, facecolor=bg, zorder=3,
    )
    ax.add_patch(box)
    if lines is not None:
        hh = min(0.55, max(0.42, h * header_ratio))
        hdr = FancyBboxPatch(
            (x, y + h - hh), w, hh,
            boxstyle="round,pad=0.02,rounding_size=0.07",
            linewidth=1.2, edgecolor=header_color, facecolor=header_color, zorder=4,
        )
        ax.add_patch(hdr)
        ax.text(
            x + w / 2, y + h - hh / 2, title,
            ha="center", va="center", color="white",
            fontsize=title_size, fontweight="bold", zorder=5,
        )
        avail = h - hh - 0.16
        step = avail / max(len(lines), 1)
        start_y = y + h - hh - 0.10 - step * 0.45
        for idx, line in enumerate(lines):
            ax.text(
                x + 0.12, start_y - idx * step, line,
                ha="left", va="center", color="#111827",
                fontsize=body_size, zorder=5,
            )
    else:
        ax.text(
            x + w / 2, y + h / 2, title,
            ha="center", va="center",
            color="#111827" if bg != header_color else "white",
            fontsize=title_size, fontweight="bold", zorder=5,
        )


def arrow(ax, x1, y1, x2, y2, label="", color=GRAY, style="-|>", ls="-",
          rad=0.0, fontsize=9.2, lx=0.0, ly=0.0, ha="center"):
    arr = FancyArrowPatch(
        (x1, y1), (x2, y2),
        arrowstyle=style, mutation_scale=14,
        linewidth=1.5, linestyle=ls, color=color,
        connectionstyle=f"arc3,rad={rad}", zorder=2,
    )
    ax.add_patch(arr)
    if label:
        mx = (x1 + x2) / 2 + lx
        my = (y1 + y2) / 2 + ly
        ax.text(
            mx, my, label, ha=ha, va="center", fontsize=fontsize,
            fontweight="bold", color=color,
            bbox=dict(boxstyle="round,pad=0.18", facecolor="white", edgecolor="none", alpha=0.92),
            zorder=6,
        )


# 1. GANTT CHART — compact 8.6 x 5.2 in -> huge, razor-sharp labels in Word
def build_gantt():
    tasks = [
        ("1. Analiz & Mimari Tasarım", 1.0, 1.5, NAVY),
        ("2. SQLite Şema & 50 SQL Seed", 2.0, 2.0, TEAL),
        ("3. Core Modelleri & DropMath", 2.5, 1.2, CYAN),
        ("4. UE3 Bellek Okuma (Win32)", 3.5, 2.2, GREEN),
        ("5. Windows DevExpress UI & Overlay", 5.0, 2.2, ACCENT),
        ("6. Linux Proton & Wayland Overlay", 6.8, 2.0, PURPLE),
        ("7. 4'lü Arama & Av Listesi (Hunt)", 7.5, 1.3, TEAL),
        ("8. ECHO-AI (Gemini/Groq) & Ayarlar", 8.3, 1.7, GOLD),
        ("9. Kısayol, Opacity & Timeout", 9.4, 1.0, CYAN),
        ("10. Birim Testleri (448 Test)", 9.8, 1.2, GREEN),
        ("11. Akademik Rapor & Kontrol", 10.5, 1.5, NAVY),
    ]
    fig, ax = plt.subplots(figsize=(8.8, 5.4), dpi=300)
    fig.patch.set_facecolor("white")
    ax.set_facecolor(LIGHT_BG)

    y_pos = list(range(len(tasks)))[::-1]
    for idx, (name, start, dur, color) in enumerate(tasks):
        y = y_pos[idx]
        ax.barh(y, dur, left=start, height=0.62, color=color, edgecolor="#111827", linewidth=0.8, alpha=0.94, zorder=3)
        ax.text(start + dur + 0.14, y, f"H{start:.1f}–H{start + dur:.1f}",
                va="center", ha="left", fontsize=9.2, color="#111827", fontweight="bold")

    ax.set_yticks(y_pos)
    ax.set_yticklabels([t[0] for t in tasks], fontsize=10.0, fontweight="bold", color="#111827")
    ax.set_xlim(0.6, 14.3)
    ax.set_xticks(range(1, 13))
    ax.set_xticklabels([f"H{i}" for i in range(1, 13)], fontsize=9.8, fontweight="bold")
    ax.set_xlabel("Proje Haftaları (Ekim – Aralık 2026)", fontsize=10.2, fontweight="bold", color=NAVY, labelpad=6)
    ax.grid(axis="x", linestyle="--", alpha=0.6, color="#9CA3AF", zorder=0)
    ax.set_title("GANT İş Akış Diyagramı — Borderlands 2 Item Pool Helper",
                 fontsize=12.5, fontweight="bold", color=NAVY, pad=10)
    ax.spines["top"].set_visible(False)
    ax.spines["right"].set_visible(False)
    plt.tight_layout()
    plt.savefig(os.path.join(OUT_DIR, "01_gantt_chart.png"), dpi=300)
    plt.close()


# 2. USE CASE DIAGRAM — 8.8 x 6.4 in
def build_use_case():
    fig, ax = plt.subplots(figsize=(8.8, 6.4), dpi=300)
    ax.set_xlim(0, 10.6)
    ax.set_ylim(0, 7.6)
    ax.axis("off")
    ax.text(5.3, 7.30, "UML Kullanım Senaryosu (Use-Case) Diyagramı",
            ha="center", va="center", fontsize=13.5, fontweight="bold", color=NAVY)

    boundary = FancyBboxPatch((2.05, 0.35), 6.5, 6.55, boxstyle="round,pad=0.05,rounding_size=0.14",
                              linewidth=1.8, edgecolor=NAVY, facecolor=LIGHT_BG, zorder=1)
    ax.add_patch(boundary)
    ax.text(5.3, 6.65, "Borderlands 2 Item Pool Helper", ha="center", va="center",
            fontsize=11.5, fontweight="bold", color=NAVY, zorder=2)

    def draw_actor(x, y, label):
        ax.add_patch(patches.Circle((x, y + 0.55), 0.20, fill=False, edgecolor=NAVY, lw=1.8))
        ax.plot([x, x], [y + 0.35, y - 0.16], color=NAVY, lw=1.8)
        ax.plot([x - 0.28, x + 0.28], [y + 0.16, y + 0.16], color=NAVY, lw=1.8)
        ax.plot([x, x - 0.22], [y - 0.16, y - 0.52], color=NAVY, lw=1.8)
        ax.plot([x, x + 0.22], [y - 0.16, y - 0.52], color=NAVY, lw=1.8)
        ax.text(x, y - 0.72, label, ha="center", va="top", fontsize=9.8, fontweight="bold", color=NAVY)

    draw_actor(0.85, 3.9, "Oyuncu\n(Kullanıcı)")
    draw_actor(9.75, 5.2, "Borderlands 2\n(Win32/Proton)")
    draw_actor(9.75, 1.9, "LLM API\n(Gemini/Groq)")

    left_cases = [
        (3.85, 5.75, "4'lü Filtreli\nDüşme Arama"),
        (3.85, 4.55, "Av Listesi (Hunt)\nEkle / Çıkar"),
        (3.85, 3.35, "Overlay Kilit,\nSürükle & Köşe"),
        (3.85, 2.15, "Kısayol, Opacity\n& Timeout Ayarı"),
        (3.85, 0.98, "ECHO-AI Sohbet\n& API Anahtarı"),
    ]
    right_cases = [
        (7.00, 5.20, "Aktif Harita Kodunu\nBellekten Okuma"),
        (7.00, 3.55, "Harita + Av Listesi\nOverlay Çizimi"),
        (7.00, 1.65, "SQLite Destekli\nAI Yanıt & Koruma"),
    ]

    for cx, cy, label in left_cases + right_cases:
        ell = Ellipse((cx, cy), width=2.65, height=0.92, edgecolor=TEAL, facecolor="white", lw=1.5, zorder=3)
        ax.add_patch(ell)
        ax.text(cx, cy, label, ha="center", va="center", fontsize=9.3, fontweight="bold", color="#111827", zorder=4)

    for _, cy, _ in left_cases:
        ax.plot([1.22, 2.52], [3.9, cy], color=GRAY, lw=1.35, zorder=2)

    ax.plot([9.38, 8.33], [5.2, 5.20], color=GREEN, lw=1.5, zorder=2)
    ax.plot([9.38, 8.33], [1.9, 1.65], color=ACCENT, lw=1.5, zorder=2)

    arrow(ax, 7.00, 4.73, 7.00, 4.02, "<<include>>", color=TEAL, ls="--", fontsize=8.8)
    arrow(ax, 5.18, 4.45, 5.68, 3.72, "<<include>>", color=TEAL, ls="--", fontsize=8.6, ly=0.22)
    arrow(ax, 5.18, 1.05, 5.68, 1.48, "<<include>>", color=ACCENT, ls="--", fontsize=8.6, ly=-0.24)

    plt.tight_layout()
    plt.savefig(os.path.join(OUT_DIR, "02_uml_use_case.png"), dpi=300)
    plt.close()


# 3. CLASS DIAGRAM — 9.0 x 7.0 in with concise, big, crystal-clear text
def build_class_diagram():
    fig, ax = plt.subplots(figsize=(9.0, 7.0), dpi=300)
    ax.set_xlim(0, 10.8)
    ax.set_ylim(0, 8.4)
    ax.axis("off")
    ax.text(5.4, 8.12, "UML Sınıf (Class) Diyagramı — Katmanlı Mimari",
            ha="center", va="center", fontsize=13.5, fontweight="bold", color=NAVY)

    draw_box(ax, 0.2, 5.55, 3.25, 2.2, "<<interface>> IDropRepository", [
        "+ GetDropsForMapAsync()",
        "+ SearchFilteredAsync()",
        "+ GetCampaignsAsync()",
        "+ GetActiveHuntDropsAsync()",
        "+ SetHuntTargetAsync()",
    ], header_color=NAVY, title_size=10.2, body_size=9.2)

    draw_box(ax, 3.75, 5.55, 3.25, 2.2, "DropEntry & DropMath", [
        "+ ItemId, EnemyId : int",
        "+ ItemName, EnemyName",
        "+ Rarity, MapCode",
        "+ ItemDropChance : decimal",
        "+ KillsForConfidence(p, c)",
    ], header_color=CYAN, title_size=10.2, body_size=9.2)

    draw_box(ax, 7.3, 5.55, 3.3, 2.2, "<<interface>> ILocationProvider", [
        "+ CurrentMapCode : string?",
        "+ Status : GameHookStatus",
        "+ event LocationChanged",
        "+ event StatusChanged",
        "+ StartAsync / DisposeAsync",
    ], header_color=GREEN, title_size=10.2, body_size=9.2)

    draw_box(ax, 0.2, 2.85, 3.25, 2.1, "SqliteDropRepository", [
        "- _connectionFactory",
        "+ SqlMigrator (50 SQL)",
        "+ NOCASE MapCode sorgu",
        "+ 4'lü birleşik filtre",
    ], header_color=TEAL, title_size=10.2, body_size=9.2)

    draw_box(ax, 3.75, 2.85, 3.25, 2.1, "OverlayVM & SettingsStore", [
        "+ Rows : OverlayRow[]",
        "+ RefreshForMapAsync()",
        "+ HotkeyBinding / Opacity",
        "+ OverlayForm / Window",
    ], header_color=ACCENT, title_size=10.2, body_size=9.2)

    draw_box(ax, 7.3, 2.85, 3.3, 2.1, "MemoryLocationProvider", [
        "- _processLocator",
        "+ Win32ProcessMemory",
        "+ LinuxProtonMemory",
        "+ Ue3ObjectWalker",
    ], header_color=GREEN, title_size=10.2, body_size=9.2)

    draw_box(ax, 0.2, 0.25, 5.0, 2.0, "ECHO-AI (Gemini / LinuxChatService)", [
        "- ApiKeyStore (DPAPI / AES-256-GCM)",
        "- ChatGuardrails & LootContextRetriever",
        "+ AskAsync(prompt, mapCode, ct)",
        "+ RequestTimeoutSeconds [10–600s]",
    ], header_color=PURPLE, title_size=10.4, body_size=9.3)

    draw_box(ax, 5.55, 0.25, 5.05, 2.0, "Sunum (MainForm / MainWindow)", [
        "+ Sekmeler: LOOT POOLS | ECHO-AI | SETTINGS",
        "+ 4'lü Arama & Hunt Onay Kutuları",
        "+ WaylandLayerShellSurface (wl_pointer)",
        "+ ChatTab & SettingsTab Kontrolleri",
    ], header_color=NAVY, title_size=10.4, body_size=9.3)

    arrow(ax, 1.82, 4.95, 1.82, 5.55, "implements", color=TEAL, ls="--", fontsize=8.8, lx=0.72)
    arrow(ax, 8.95, 4.95, 8.95, 5.55, "implements", color=GREEN, ls="--", fontsize=8.8, lx=-0.76)
    arrow(ax, 3.75, 3.9, 3.45, 3.9, "", color=GRAY)
    arrow(ax, 7.00, 3.9, 7.30, 3.9, "", color=GRAY)
    arrow(ax, 5.38, 4.95, 5.38, 5.55, "uses", color=CYAN, ls="--", fontsize=8.8, lx=0.42)
    arrow(ax, 1.82, 2.25, 1.82, 2.85, "queries", color=PURPLE, fontsize=8.8, lx=0.58)
    arrow(ax, 7.2, 2.25, 5.7, 2.85, "binds", color=NAVY, fontsize=8.8, lx=0.42)
    arrow(ax, 5.55, 1.25, 5.20, 1.25, "", color=PURPLE)

    plt.tight_layout()
    plt.savefig(os.path.join(OUT_DIR, "03_uml_class.png"), dpi=300)
    plt.close()


# 4. ACTIVITY DIAGRAM — 8.6 x 7.4 in, generous diamonds so text NEVER touches edges
def build_activity():
    fig, ax = plt.subplots(figsize=(8.6, 7.4), dpi=300)
    ax.set_xlim(0, 10.6)
    ax.set_ylim(0, 9.2)
    ax.axis("off")
    ax.text(5.3, 8.90, "UML Etkinlik (Activity) Diyagramı — Harita & Overlay Akışı",
            ha="center", va="center", fontsize=13.0, fontweight="bold", color=NAVY)

    ax.add_patch(patches.Circle((4.6, 8.35), 0.18, facecolor=NAVY, edgecolor=NAVY, zorder=4))

    def act(x, y, w, h, text, color=TEAL):
        box = FancyBboxPatch((x - w / 2, y - h / 2), w, h, boxstyle="round,pad=0.04,rounding_size=0.18",
                             lw=1.6, edgecolor=color, facecolor="white", zorder=3)
        ax.add_patch(box)
        ax.text(x, y, text, ha="center", va="center", fontsize=9.8, fontweight="bold", color="#111827", zorder=4)

    def diamond(x, y, rx, ry, text):
        pts = [(x, y + ry), (x + rx, y), (x, y - ry), (x - rx, y)]
        ax.add_patch(patches.Polygon(pts, closed=True, facecolor="#FEF3C7", edgecolor=ACCENT, lw=1.6, zorder=3))
        ax.text(x, y, text, ha="center", va="center", fontsize=9.2, fontweight="bold", color="#78350F", zorder=4)

    act(4.6, 7.55, 6.2, 0.62, "Uygulama Başlatılır & SQLite Migrasyon (50 SQL)", NAVY)
    act(4.6, 6.50, 6.2, 0.62, "Bellek Tarayıcı Başlar (Win32 / Linux Proton)", TEAL)
    diamond(4.6, 5.25, 1.55, 0.68, "Borderlands2.exe\nBulundu mu?")
    act(8.65, 5.25, 3.0, 0.78, "Bekle & Av Listesini\nGöster", GRAY)
    act(4.6, 3.90, 6.4, 0.65, "GObjects / GNames Çözümle & Harita Kodunu Oku", GREEN)
    diamond(4.6, 2.65, 1.45, 0.65, "Harita Kodu\nDeğişti mi?")
    act(4.6, 1.45, 6.8, 0.64, "SQLite: Harita Havuzu (Kalın) + Av Listesi (Normal)", CYAN)
    act(4.6, 0.45, 6.8, 0.62, "Overlay Çiz: Win32 / Wayland Layer-Shell + Opacity", PURPLE)

    arrow(ax, 4.6, 8.17, 4.6, 7.88, color=NAVY)
    arrow(ax, 4.6, 7.22, 4.6, 6.83, color=NAVY)
    arrow(ax, 4.6, 6.17, 4.6, 5.95, color=TEAL)
    arrow(ax, 6.18, 5.25, 7.12, 5.25, "Hayır", color=ACCENT, fontsize=9.2, ly=0.26)
    arrow(ax, 8.65, 5.66, 7.72, 6.50, "Tekrar Dene", color=GRAY, ls="--", rad=0.25, fontsize=9.0, lx=0.52, ly=0.28)
    arrow(ax, 4.6, 4.55, 4.6, 4.24, "Evet", color=GREEN, fontsize=9.2, lx=0.45)
    arrow(ax, 4.6, 3.56, 4.6, 3.32, color=GREEN)
    arrow(ax, 3.12, 2.65, 1.35, 3.90, "Hayır", color=GRAY, ls="--", rad=-0.30, fontsize=9.0, lx=-0.52)
    arrow(ax, 4.6, 1.98, 4.6, 1.79, "Evet", color=CYAN, fontsize=9.2, lx=0.45)
    arrow(ax, 4.6, 1.11, 4.6, 0.78, color=PURPLE)
    arrow(ax, 1.18, 0.45, 0.75, 3.90, "Yeni Döngü", color=PURPLE, ls="--", rad=-0.22, fontsize=8.8, lx=-0.10)

    plt.tight_layout()
    plt.savefig(os.path.join(OUT_DIR, "04_uml_activity.png"), dpi=300)
    plt.close()


# 5. SEQUENCE DIAGRAM — 9.0 x 6.8 in with crisp 9.5–10pt labels
def build_sequence():
    fig, ax = plt.subplots(figsize=(9.0, 6.8), dpi=300)
    ax.set_xlim(0, 10.8)
    ax.set_ylim(0, 8.2)
    ax.axis("off")
    ax.text(5.4, 7.92, "UML Sıralama (Sequence) Diyagramı — Harita & ECHO-AI",
            ha="center", va="center", fontsize=13.0, fontweight="bold", color=NAVY)

    lifelines = [
        (0.95, "Oyuncu /\nBL2.exe", NAVY),
        (2.75, "Memory\nProvider", GREEN),
        (4.55, "SQLite\nRepo", TEAL),
        (6.35, "Overlay\nForm/Win", ACCENT),
        (8.15, "ECHO-AI\nService", PURPLE),
        (9.85, "Gemini /\nGroq API", CYAN),
    ]
    for x, label, col in lifelines:
        draw_box(ax, x - 0.78, 6.92, 1.56, 0.72, label, header_color=col, bg=col, title_size=9.4)
        ax.plot([x, x], [6.92, 0.35], color="#9CA3AF", linestyle="--", lw=1.3, zorder=1)

    ax.text(0.18, 6.52, "[A] Otomatik Harita Değişimi ve Overlay Yenileme", fontsize=9.5, fontweight="bold", color=GREEN,
            bbox=dict(boxstyle="round,pad=0.22", facecolor="#ECFDF5", edgecolor=GREEN, lw=1.0))

    msgs_a = [
        (0.95, 2.75, 5.95, "1: PersistentLevel yüklenir", GREEN),
        (2.75, 6.35, 5.40, "2: LocationChanged(mapCode)", GREEN),
        (6.35, 4.55, 4.85, "3: GetDropsForMap + Hunt", TEAL),
        (4.55, 6.35, 4.30, "4: DropEntry[] (Kalın + Normal)", TEAL),
        (6.35, 0.95, 3.75, "5: Overlay çizilir (Win32 / Wayland)", ACCENT),
    ]
    for x1, x2, y, lbl, col in msgs_a:
        arrow(ax, x1, y, x2, y, lbl, color=col, fontsize=9.0, ly=0.22)

    ax.text(0.18, 3.18, "[B] ECHO-AI Veritabanı Destekli Soru-Cevap Akışı", fontsize=9.5, fontweight="bold", color=PURPLE,
            bbox=dict(boxstyle="round,pad=0.22", facecolor="#F5F3FF", edgecolor=PURPLE, lw=1.0))

    msgs_b = [
        (0.95, 8.15, 2.60, "6: AskAsync('Unkempt Harold?', mapCode)", PURPLE),
        (8.15, 4.55, 2.08, "7: Guardrails OK → SQLite Context Sorgu", TEAL),
        (4.55, 8.15, 1.58, "8: Savage Lee (%10, 50%:7, 90%:22)", TEAL),
        (8.15, 9.85, 1.12, "9: HTTPS POST (Timeout)", CYAN),
        (9.85, 8.15, 0.72, "10: JSON / 503 Yedeği", CYAN),
        (8.15, 0.95, 0.38, "11: ChatReply ekranda gösterilir", PURPLE),
    ]
    for x1, x2, y, lbl, col in msgs_b:
        arrow(ax, x1, y, x2, y, lbl, color=col, fontsize=8.9, ly=0.20)

    plt.tight_layout()
    plt.savefig(os.path.join(OUT_DIR, "05_uml_sequence.png"), dpi=300)
    plt.close()


# 6. INTERACTION DIAGRAM — 8.8 x 6.2 in, ZERO label overlap!
def build_interaction():
    fig, ax = plt.subplots(figsize=(8.8, 6.2), dpi=300)
    ax.set_xlim(0, 10.6)
    ax.set_ylim(0, 7.2)
    ax.axis("off")
    ax.text(5.3, 6.88, "UML Etkileşim (Interaction / Communication) Diyagramı",
            ha="center", va="center", fontsize=13.0, fontweight="bold", color=NAVY)

    draw_box(ax, 0.3, 4.85, 2.6, 1.15, ":MainForm /\n:MainWindow", header_color=NAVY, bg="#EBF8FF", title_size=10.5)
    draw_box(ax, 4.0, 4.85, 2.6, 1.15, ":OverlaySettings\nStore", header_color=ACCENT, bg="#FFFBEB", title_size=10.5)
    draw_box(ax, 7.7, 4.85, 2.6, 1.15, ":OverlayForm /\n:OverlayWindow", header_color=TEAL, bg="#E6FFFA", title_size=10.5)

    draw_box(ax, 0.3, 0.95, 2.6, 1.15, ":MemoryLocation\nProvider", header_color=GREEN, bg="#F0FFF4", title_size=10.5)
    draw_box(ax, 4.0, 0.95, 2.6, 1.15, ":SqliteDrop\nRepository", header_color=CYAN, bg="#EBF8FF", title_size=10.5)
    draw_box(ax, 7.7, 0.95, 2.6, 1.15, ":WaylandLayer\n/ Win32 API", header_color=PURPLE, bg="#FAF5FF", title_size=10.5)

    arrow(ax, 2.9, 5.45, 4.0, 5.45, "1: Save()", color=ACCENT, fontsize=9.2, ly=0.32)
    arrow(ax, 6.6, 5.45, 7.7, 5.45, "2: Changed", color=ACCENT, fontsize=9.2, ly=0.32)
    arrow(ax, 1.35, 4.85, 1.35, 2.10, "3: StartAsync()", color=GREEN, fontsize=9.2, lx=-0.10, ly=0.15)
    arrow(ax, 2.9, 1.95, 7.7, 4.95, "4: LocationChanged", color=GREEN, fontsize=9.2, rad=-0.12, lx=-0.55, ly=0.45)
    arrow(ax, 8.35, 4.85, 5.95, 2.10, "5: GetDropsForMap()", color=CYAN, fontsize=9.2, lx=0.55, ly=-0.55)
    arrow(ax, 9.25, 4.85, 9.25, 2.10, "6: PresentFrame()\n/ RegisterHotKey()", color=PURPLE, fontsize=9.0, lx=0.05)
    arrow(ax, 2.45, 4.85, 4.65, 2.10, "7: Search &\nSetHuntTarget()", color=NAVY, fontsize=9.0, lx=-0.65, ly=0.30)

    plt.tight_layout()
    plt.savefig(os.path.join(OUT_DIR, "06_uml_interaction.png"), dpi=300)
    plt.close()


# 7. ER DIAGRAM — 9.0 x 7.0 in, crisp readable columns & PK/FK
def build_er_diagram():
    fig, ax = plt.subplots(figsize=(9.0, 7.0), dpi=300)
    ax.set_xlim(0, 10.8)
    ax.set_ylim(0, 8.4)
    ax.axis("off")
    ax.text(5.4, 8.12, "Veritabanı Varlık-İlişki (ER) Diyagramı — SQLite 3",
            ha="center", va="center", fontsize=13.5, fontweight="bold", color=NAVY)

    draw_box(ax, 0.2, 5.65, 2.65, 1.95, "campaign", [
        "PK campaign_id",
        "UQ code : TEXT",
        "   display_name",
    ], header_color=NAVY, title_size=10.8, body_size=9.5)

    draw_box(ax, 3.65, 5.45, 3.2, 2.15, "location", [
        "PK location_id",
        "UQ map_code : TEXT",
        "UQ display_name",
        "FK campaign_id",
    ], header_color=TEAL, title_size=10.8, body_size=9.5)

    draw_box(ax, 7.65, 5.45, 2.95, 2.15, "enemy", [
        "PK enemy_id",
        "   name, kind",
        "FK location_id",
        "UQ (name, loc_id)",
    ], header_color=GREEN, title_size=10.8, body_size=9.5)

    draw_box(ax, 0.2, 2.75, 2.8, 2.15, "item", [
        "PK item_id",
        "UQ name : TEXT",
        "   rarity (10 kademe)",
        "   item_type, mfr",
    ], header_color=PURPLE, title_size=10.8, body_size=9.5)

    draw_box(ax, 3.85, 2.85, 2.95, 1.95, "loot_pool_item", [
        "PK,FK loot_pool_id",
        "PK,FK item_id",
        "      weight : REAL",
    ], header_color=CYAN, title_size=10.8, body_size=9.5)

    draw_box(ax, 7.65, 2.75, 2.95, 2.15, "loot_pool", [
        "PK loot_pool_id",
        "FK enemy_id",
        "   pool_code",
        "   drop_chance (0..1]",
    ], header_color=ACCENT, title_size=10.8, body_size=9.5)

    draw_box(ax, 0.2, 0.25, 3.45, 1.75, "hunt_target", [
        "PK,FK item_id (CASCADE)",
        "PK,FK enemy_id (CASCADE)",
        "      is_active, added_at",
    ], header_color=RED, title_size=10.6, body_size=9.3)

    draw_box(ax, 4.0, 0.25, 3.0, 1.75, "schema_migration", [
        "PK script_name",
        "   checksum (SHA-256)",
        "   applied_at",
    ], header_color=GRAY, title_size=10.6, body_size=9.3)

    draw_box(ax, 7.35, 0.25, 3.25, 1.75, "VIEW v_item_drop_chance", [
        "Birleştirir: 6 ana tablo",
        "Hesaplar: item_drop_chance",
        "& rarity_rank (0..9)",
    ], header_color=NAVY, bg="#EDF2F7", title_size=10.2, body_size=9.3)

    arrow(ax, 2.85, 6.55, 3.65, 6.55, "1:N", color=NAVY, fontsize=9.2, ly=0.25)
    arrow(ax, 6.85, 6.55, 7.65, 6.55, "1:N", color=TEAL, fontsize=9.2, ly=0.25)
    arrow(ax, 9.12, 5.45, 9.12, 4.90, "1:N", color=GREEN, fontsize=9.2, lx=0.42)
    arrow(ax, 7.65, 3.82, 6.80, 3.82, "1:N", color=ACCENT, fontsize=9.2, ly=0.25)
    arrow(ax, 3.00, 3.82, 3.85, 3.82, "1:N", color=PURPLE, fontsize=9.2, ly=0.25)
    arrow(ax, 1.60, 2.75, 1.60, 2.00, "1:N", color=RED, fontsize=9.2, lx=0.40)
    arrow(ax, 7.95, 5.45, 3.65, 1.55, "1:N", color=RED, ls="--", rad=0.12, fontsize=9.0, lx=-1.75, ly=-1.55)

    plt.tight_layout()
    plt.savefig(os.path.join(OUT_DIR, "07_er_diagram.png"), dpi=300)
    plt.close()


if __name__ == "__main__":
    build_gantt()
    build_use_case()
    build_class_diagram()
    build_activity()
    build_sequence()
    build_interaction()
    build_er_diagram()
    print("Regenerated all 7 large-font diagrams in", OUT_DIR)
