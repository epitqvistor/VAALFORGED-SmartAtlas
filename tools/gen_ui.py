"""Writes SmartAtlasTabWide.ui and SmartAtlasTabCompact.ui, for All The Commands windows that say how large a tab is.
SmartAtlasTab.ui, for older ones (a 1390x756 tab), is kept by hand.

    python tools/gen_ui.py

Stock 3.29 controls only, ids unique in the whole file, UTF-16LE with BOM and CRLF. A Label made in code has no font and
draws nothing, so every text lives here. A caption that does not fit its button wraps onto a second line.
"""
from pathlib import Path

DIR = Path(__file__).resolve().parent.parent / 'mods/smartatlas/client-assets/Metadata/UI/Mods/smartatlas'
H = 1224
# tab width and saved-trees column; SmartAtlasProtocol.TabUiFor has the same widths
LAYOUTS = {'Wide': (2330, 876), 'Compact': (1890, 620)}

# The palette of All The Commands 2.1 (its tools/gen_ui.py): black, red, warm white. Accent red is never text.
HEADING = GOLD = CAPTION = 'rgb( 255, 122, 92 )'
TEXT, MUTED, FAINT, BRIGHT = 'rgb( 255, 246, 238 )', 'rgb( 224, 207, 198 )', 'rgb( 196, 174, 164 )', 'rgb( 255, 255, 255 )'
CARD, WELL, RAISED = 'argb( 255, 13, 8, 8 )', 'argb( 255, 7, 5, 5 )', 'argb( 255, 36, 20, 21 )'
SELECTED, ACCENT, ACCENT_BRIGHT = 'argb( 255, 122, 24, 20 )', 'argb( 255, 179, 35, 29 )', 'rgb( 255, 90, 69 )'
EDGE = WELL_EDGE = BUTTON_EDGE = 'rgb( 90, 32, 35 )'
EDGE_STRONG, STRIPE = 'rgb( 156, 45, 45 )', 'argb( 255, 20, 13, 13 )'
SUCCESS_BG, SUCCESS_EDGE = 'argb( 255, 18, 48, 21 )', 'rgb( 63, 138, 58 )'
ERROR_BG, ERROR_EDGE = 'argb( 255, 46, 15, 13 )', 'rgb( 138, 58, 42 )'
SMALL, SMALLSC, NORMAL, NORMALSC = 'Fonts.SmallNormal', 'Fonts.SmallNormalSC', 'Fonts.Normal', 'Fonts.NormalSC'

out, ind = [], 0


def w(s=''):
    out.append('\t' * ind + s if s else '')


class block:
    """with block(...): a control with children; block(...).leaf() for one without."""

    def __init__(self, kind, id, x, y, wd, h, *extra, hidden=False):
        global ind
        w()
        w(f'begin {kind}')
        ind += 1
        for line in (f'id = {id};', f'location = {x}, {y};', f'size = {wd}, {h};'):
            w(line)
        if hidden:
            w('visible = false;')
        for line in extra:
            w(line)

    def __enter__(self):
        return self

    def __exit__(self, *_):
        global ind
        ind -= 1
        w('end')

    def leaf(self):
        self.__exit__()


def label(id, x, y, wd, h, text='', font=SMALL, colour=TEXT, align='MiddleLeft', hidden=False):
    block('Label', id, x, y, wd, h, 'auto_size = false;', f'text_align = {align};', f'font = {font};',
          f'foreground_colour = {colour};', 'mouse_enabled = false;', f'text = "{text}";', hidden=hidden).leaf()


def frame(id, x, y, wd, h, bg, edge=None, hidden=False, passive=False):
    extra = ['mouse_enabled = false;'] if passive else []
    extra.append(f'background_colour = {bg};')
    if edge:
        extra.append(f'pixel_border_colour = {edge};')
    return block('Frame', id, x, y, wd, h, *extra, hidden=hidden)


def button(name, x, y, wd, h, text, primary=False, font=SMALLSC, hidden=False, highlight=False):
    bg, edge = (ACCENT, ACCENT_BRIGHT) if primary else (RAISED, BUTTON_EDGE)
    with block('BasicButton', f'{name}_button', x, y, wd, h, 'mouse_enabled = true;', f'background_colour = {bg};',
               f'pixel_border_colour = {edge};', hidden=hidden):
        if highlight:
            frame(f'{name}_highlight', 0, 0, wd, h, SELECTED, ACCENT_BRIGHT, True, True).leaf()
        label(f'{name}_label', 0, 0, wd, h, text, font, BRIGHT if primary else TEXT, 'MiddleCentre')


def title(id, wd, text, number=None):
    """A card's title: an optional red step badge with its number, the text, a thin red rule under it."""
    x = 16
    if number is not None:
        with frame(f'{id}_badge', 16, 15, 28, 28, ACCENT, ACCENT_BRIGHT, passive=True):
            label(f'{id}_badge_label', 0, 0, 28, 28, str(number), SMALL, BRIGHT, 'MiddleCentre')
        x = 54
    label(id, x, 12, wd - x - 16, 34, text, NORMALSC, HEADING)
    frame(f'{id}_rule', 16, 48, wd - 32, 1, EDGE_STRONG, passive=True).leaf()


def tab(R, S, name):
    I = R - S - 14      # the import column
    W = I - 32          # inside a card
    with block('Frame', 'sa_tab_root', 6, 6, R, H, 'mouse_enabled = true;', 'propagate_properties = false;'):
        with frame('import_panel', 0, 0, I, 292, CARD, EDGE):
            title('link_caption', I, 'CHOOSE A TREE', 1)
            with frame('link_box', 16, 56, W, 46, WELL, BUTTON_EDGE):
                label('link_value', 12, 0, W - 24, 46, 'Copy a link, then press Paste link.', SMALL, FAINT)
            button('paste', 16, 112, 240, 50, 'Paste link', True)
            button('clear', 266, 112, 150, 50, 'Clear')
            label('target_caption', 16, 178, 400, 30, 'Target Atlas', SMALLSC, CAPTION)
            # Atlas 1 | 2 | 3 as one switch: three halves side by side in a well, the picked one red.
            with frame('target_switch', 16, 214, 630, 56, WELL, EDGE):
                for i in range(3):
                    button(f'target_{i + 1}', 210 * i, 0, 210, 56, f'Atlas {i + 1}', font=NORMALSC, highlight=True)
            button('reset', I - 376, 214, 360, 56, 'Reset Atlas 1 to empty')
        with frame('preview_panel', 0, 304, I, 508, CARD, EDGE):
            title('preview_caption', I, 'CHECK THE PREVIEW', 2)
            with frame('preview_well', 16, 56, W, 440, WELL, WELL_EDGE):
                for i in range(10):
                    if i % 2:
                        frame(f'row_{i}_stripe', 1, 44 * i, W - 2, 44, STRIPE, passive=True).leaf()
                    label(f'row_{i}_label', 14, 44 * i, 230, 44, '', NORMAL, MUTED, hidden=True)
                    label(f'row_{i}_value', 254, 44 * i, W - 266, 44, '', NORMAL, TEXT, hidden=True)
        with frame('apply_panel', 0, 824, I, 400, CARD, EDGE):
            title('apply_caption', I, 'APPLY', 3)
            half = (W - 12) // 2
            button('payment', 16, 56, half, 50, 'Pay with: respec points', hidden=True)
            button('valid_part', 28 + half, 56, half, 50, 'Preview valid part only', hidden=True)
            button('apply', 16, 118, W, 72, 'Import and apply Atlas', True, NORMALSC)
            label('status_caption', 16, 206, 400, 30, 'Status', SMALLSC, CAPTION)
            # A green or red bar behind the status after a result (SmartAtlasTab shows one). Two lines: a label wraps.
            frame('status_bar_ok', 16, 238, W, 80, SUCCESS_BG, SUCCESS_EDGE, hidden=True, passive=True).leaf()
            frame('status_bar_error', 16, 238, W, 80, ERROR_BG, ERROR_EDGE, hidden=True, passive=True).leaf()
            label('status_value', 28, 238, W - 24, 80, '', NORMAL, MUTED)
            label('status_detail', 16, 326, W, 60, '', SMALL, MUTED)
        with frame('saved_panel', I + 14, 0, S, H, CARD, EDGE):
            V = S - 32
            title('saved_caption', S, 'MY SAVED TREES')
            label('saved_hint', 16, 48, V, 30, 'Saves the target Atlas.', SMALL, MUTED)
            label('save_name_caption', 16, 84, V, 26, 'Name', SMALLSC, CAPTION)
            # A TextBox clips its own border away where its edge falls between two pixels, so a frame draws it too.
            frame('save_name_edge', 16, 112, V - 170, 46, WELL, BUTTON_EDGE, passive=True).leaf()
            block('TextBox', 'save_name_box', 16, 112, V - 170, 46, 'font = Fonts[ "TextBox" ].Normal;',
                  'caret_colour = Colours.White;', f'foreground_colour = {BRIGHT};', f'background_colour = {WELL};',
                  f'pixel_border_colour = {BUTTON_EDGE};', 'text = "";').leaf()
            button('save', S - 176, 112, 160, 46, 'Save', True)
            label('saved_status', 16, 164, V, 66, '', SMALL, MUTED)
            label('saved_empty', 16, 240, V, 44, 'No saved trees yet.', NORMAL, FAINT)
            # A 32-character name needs the whole width, so the buttons sit on the line below it.
            for i in range(10):
                with frame(f'saved_{i}_row', 16, 240 + 97 * i, V, 89, WELL, WELL_EDGE, hidden=True):
                    label(f'saved_{i}_name', 12, 4, V - 24, 38, '', NORMAL, TEXT)
                    label(f'saved_{i}_info', 12, 46, V - 282, 36, '', SMALL, MUTED)
                    button(f'saved_{i}_load', V - 256, 43, 116, 40, 'Load')
                    button(f'saved_{i}_delete', V - 132, 43, 124, 40, 'Delete')
    text = ('// Smart Atlas - the tab inside All The Commands, loaded into the tab\'s page with IUiService.CreateWindowInto.\n'
            '// Generated by tools/gen_ui.py: edit that, not this file.\n\n<DEFINITIONS>\n' + '\n'.join(out) + '\n')
    (DIR / f'SmartAtlasTab{name}.ui').write_bytes(b'\xff\xfe' + text.replace('\n', '\r\n').encode('utf-16-le'))
    out.clear()


for name, (width, saved) in LAYOUTS.items():
    tab(width, saved, name)
