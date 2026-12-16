"""Writes SmartAtlasTabWide.ui and SmartAtlasTabCompact.ui, for All The Commands windows that say how large a tab is.
SmartAtlasTab.ui, for older ones (a 1390x756 tab), is kept by hand.

    python tools/gen_ui.py

Drawn after the approved mockup: choose a tree and apply it on the left, its passives in the middle, the saved trees on
the right. TabSizes.cs has the sizes the code places controls by (a test compares them).

Stock 3.29 controls only, ids unique in the whole file, UTF-16LE with BOM and CRLF. A Label made in code has no font and
draws nothing, so every text lives here. A caption that does not fit its button wraps onto a second line.
The images are this mod's own copy of All The Commands' textures (art-src/ui-atlas.png, encoded as Ui.dds): LECE 1.8.0
refuses a .ui that names another mod's images. mod.json lists the ones in use for the game's sprite list
(nativeClient.spritePatches); a new one is added there too (a test compares them).
"""
from pathlib import Path

DIR = Path(__file__).resolve().parent.parent / 'mods/smartatlas/client-assets/Metadata/UI/Mods/smartatlas'
SKIN = 'Art/2DArt/UIImages/Mods/smartatlas/'
H, GAP, PAD, APPLY = 1224, 14, 24, 838
# tab width: the three columns (TabSizes); SmartAtlasProtocol.TabUiFor has the same widths
LAYOUTS = {'Wide': (2330, 690, 886, 726), 'Compact': (1890, 560, 716, 586)}
PAGER_BUTTONS, PAGER_TOP = 7, 1156
DETAILS, PASSIVES, SAVED = 9, 22, 8
# All The Commands' border colours by the names of the images
LINES = {'Edge': (90, 32, 35), 'Strong': (156, 45, 45), 'Bright': (255, 90, 69), 'Done': (63, 138, 58), 'Failed': (138, 58, 42)}

# All The Commands' palette (its tools/gen_ui.py): black, red, warm white. Accent red is never text.
WELL = 'argb( 255, 7, 5, 5 )'
SELECTED, ACCENT_BRIGHT = 'argb( 255, 122, 24, 20 )', 'rgb( 255, 90, 69 )'
EDGE, EDGE_STRONG = 'rgb( 90, 32, 35 )', 'rgb( 156, 45, 45 )'
STRIPE, RULE, LINE = 'argb( 255, 20, 13, 13 )', 'argb( 255, 156, 45, 45 )', 'argb( 255, 60, 26, 28 )'
HEADING = 'rgb( 255, 122, 92 )'
TEXT, MUTED, FAINT, BRIGHT = 'rgb( 255, 246, 238 )', 'rgb( 224, 207, 198 )', 'rgb( 196, 174, 164 )', 'rgb( 255, 255, 255 )'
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


def border(colour):
    """Lines of one of All The Commands' colours (drawn by its tools/gen_ui_art.py: LINES) around the inside of a frame.
    Images and not pixel_border_colour: that line is one unit, which at most resolutions is under a pixel and partly not
    drawn."""
    name = next(n for n, c in LINES.items() if colour == f'rgb( {c[0]}, {c[1]}, {c[2]} )')
    pieces = ('Corner', 'Across', 'Corner', 'Down', 'Down', 'Corner', 'Across', 'Corner')
    return ['border = normal, ' + ', '.join(f'"{SKIN}Line{name}{piece}"' for piece in pieces) + ';', 'border_position = inside;']


def frame(id, x, y, wd, h, bg=None, edge=None, hidden=False, passive=False, art=None):
    """bg is a flat colour, art one of the images instead of it; only Panel is made to tile."""
    extra = [f'background = "{SKIN}{art}", {"tile" if art == "Panel" else "stretch"};'] if art else []
    if passive:
        extra.append('mouse_enabled = false;')
    if bg:
        extra.append(f'background_colour = {bg};')
    if edge:
        extra += border(edge)
    return block('Frame', id, x, y, wd, h, *extra, hidden=hidden)


def line(id, x, y, wd, h, colour):
    frame(id, x, y, wd, h, colour, passive=True).leaf()


def button(name, x, y, wd, h, text, look='Button', font=SMALLSC, hidden=False, gems=False):
    """A Button drawn from three images: it lights up under the mouse and sinks when pressed. look: 'Button', 'Primary' (a
    main action), 'Lit' (dark red) or 'Choice' (with a {name}_highlight the code shows on the picked one)."""
    primary = look == 'Primary'
    art = 'Primary' if primary else 'Button'
    with block('Button', f'{name}_button', x, y, wd, h, 'mouse_enabled = true;', 'draw_mode = DrawModeStretched;',
               *(f'{state.lower()}_image = "{SKIN}{art}{state}";' for state in ('Normal', 'Hover', 'Pressed')), hidden=hidden):
        frame(f'{name}_edge', 0, 0, wd, h, None, ACCENT_BRIGHT if look in ('Primary', 'Lit') else EDGE, passive=True).leaf()
        if look == 'Lit':
            frame(f'{name}_lit', 0, 0, wd, h, SELECTED, ACCENT_BRIGHT, passive=True).leaf()
        if look == 'Choice':
            frame(f'{name}_highlight', 0, 0, wd, h, None, ACCENT_BRIGHT, hidden=True, passive=True, art='PrimaryNormal').leaf()
        if gems:
            for side, gx in (('left', 14), ('right', wd - 34)):
                frame(f'{name}_gem_{side}', gx, (h - 20) // 2, 20, 20, passive=True, art='ButtonGem').leaf()
        label(f'{name}_label', 0, 0, wd, h, text, font, BRIGHT if look in ('Primary', 'Lit') else TEXT, 'MiddleCentre')


def title(id, wd, text, number=None):
    """A panel's title as in the other tabs: its step badge and that badge's green twin with a tick, a red line under it
    and a gem at its right end."""
    x = PAD
    if number is not None:
        with frame(f'{id}_badge', PAD, PAD, 34, 34, None, ACCENT_BRIGHT, passive=True, art='PrimaryNormal'):
            label(f'{id}_badge_label', 0, 0, 34, 34, str(number), NORMAL, BRIGHT, 'MiddleCentre')
        with frame(f'{id}_done', PAD, PAD, 34, 34, SUCCESS_BG, SUCCESS_EDGE, hidden=True, passive=True):
            frame(f'{id}_tick', 5, 5, 24, 24, passive=True, art='Tick').leaf()
        x += 46
    label(id, x, PAD, wd - x - PAD - 30, 34, text, NORMALSC, HEADING)
    line(f'{id}_rule', PAD, PAD + 38, wd - 2 * PAD, 2, RULE)
    frame(f'{id}_ornament', wd - PAD - 20, PAD + 7, 20, 20, passive=True, art='Ornament').leaf()


def pager(prefix, wd):
    """< 1 2 ... >: the code centres the buttons in use and hides them all when there is one page (TabSizes.PagerLeft)."""
    for i in range(PAGER_BUTTONS + 2):
        last = i == PAGER_BUTTONS + 1
        name = f'{prefix}_prev' if i == 0 else f'{prefix}_next' if last else f'{prefix}_page_{i - 1}'
        button(name, PAD + i * 4, PAGER_TOP, 56, 44, '<' if i == 0 else '>' if last else str(i),
               'Choice' if 0 < i <= PAGER_BUTTONS else 'Button', SMALL, hidden=True)


def choose(I):
    W = I - 2 * PAD
    with frame('import_panel', 0, 0, I, H - APPLY - GAP, None, EDGE, art='Panel'):
        title('link_caption', I, 'Choose a tree', 1)
        with frame('link_box', PAD, 78, W, 48, WELL, EDGE_STRONG):
            label('link_value', 12, 0, W - 24, 48, 'Copy a link, then press Paste link.', NORMAL, FAINT)
        button('paste', PAD, 134, 220, 48, 'Paste link', 'Lit')
        button('clear', PAD + 228, 134, 140, 48, 'Clear')
        label('target_caption', PAD, 192, W, 28, 'Target Atlas', SMALLSC, HEADING)
        each = (W - 16) // 3
        for i in range(3):
            button(f'target_{i + 1}', PAD + i * (each + 8), 222, each, 56, f'Atlas {i + 1}', 'Choice', NORMALSC)
        button('reset', PAD, 290, W, 56, 'Reset Atlas 1 to empty')


def apply(I):
    W = I - 2 * PAD
    with frame('apply_panel', 0, H - APPLY, I, APPLY, None, EDGE, art='Panel'):
        title('apply_caption', I, 'Apply', 3)
        button('payment', PAD, 78, W, 50, 'Pay with: respec points')
        button('valid_part', PAD, 136, W, 50, 'Preview valid part only')
        button('apply', PAD, 194, W, 76, 'Import and apply Atlas', 'Primary', NORMALSC, gems=True)
        label('status_caption', PAD, 280, W, 28, 'Status', SMALLSC, HEADING)
        # The code makes these as tall as the status needs (TabSizes.StatusHeight) and moves what is below under them.
        frame('status_bar_ok', PAD, 312, W, 48, SUCCESS_BG, SUCCESS_EDGE, hidden=True, passive=True).leaf()
        frame('status_bar_error', PAD, 312, W, 48, ERROR_BG, ERROR_EDGE, hidden=True, passive=True).leaf()
        label('status_value', PAD + 14, 312, W - 28, 48, '', NORMAL, MUTED)
        label('status_detail', PAD + 14, 366, W - 28, 56, '', SMALL, MUTED)
        line('details_rule', PAD, 448, W, 2, EDGE.replace('rgb( ', 'argb( 255, '))
        for i in range(DETAILS):
            label(f'row_{i}_label', PAD, 456 + 40 * i, 116, 40, '', SMALL, FAINT, hidden=True)
            label(f'row_{i}_value', PAD + 120, 456 + 40 * i, W - 120, 40, '', SMALL, TEXT, 'MiddleRight', hidden=True)


def preview(x, M):
    W, points = M - 2 * PAD, 190
    with frame('preview_panel', x, 0, M, H, None, EDGE, art='Panel'):
        title('preview_caption', M, 'Check the preview', 2)
        label('passive_head', PAD + 18, 72, W - points - 40, 48, 'Passive', NORMAL, MUTED)
        label('points_head', PAD + W - points, 72, points - 18, 48, 'Points', NORMAL, MUTED, 'MiddleRight')
        line('points_rule', PAD + W - points, 74, 2, 46, EDGE.replace('rgb( ', 'argb( 255, '))
        line('head_line', PAD, 120, W, 2, RULE)
        label('passive_empty', PAD + 18, 130, W - 36, 80, '', NORMAL, FAINT)
        for i in range(PASSIVES):
            with frame(f'passive_{i}_row', PAD, 122 + 46 * i, W, 46, STRIPE if i % 2 == 0 else None, hidden=True, passive=True):
                label(f'passive_{i}_name', 18, 0, W - points - 40, 46, '', NORMAL, TEXT)
                label(f'passive_{i}_points', W - points, 0, points - 18, 46, '', NORMAL, BRIGHT, 'MiddleRight')
        pager('passive', M)


def saved(x, S):
    W = S - 2 * PAD
    with frame('saved_panel', x, 0, S, H, None, EDGE, art='Panel'):
        title('saved_caption', S, 'My saved trees')
        label('saved_hint', PAD, 72, W, 34, 'Saves the target Atlas.', NORMAL, MUTED)
        label('save_name_caption', PAD, 110, W, 28, 'Name', SMALLSC, HEADING)
        # The box and its border are a frame behind a see-through TextBox, whose own border would be a unit thick.
        frame('save_name_edge', PAD, 140, W - 128, 50, WELL, EDGE_STRONG, passive=True).leaf()
        block('TextBox', 'save_name_box', PAD + 6, 142, W - 140, 46, 'font = Fonts[ "TextBox" ].Normal;',
              'caret_colour = Colours.White;', f'foreground_colour = {BRIGHT};', 'background_colour = argb( 0, 0, 0, 0 );',
              'pixel_border_colour = argb( 0, 0, 0, 0 );', 'text = "";').leaf()
        button('save', PAD + W - 120, 140, 120, 50, 'Save', 'Primary')
        label('saved_status', PAD, 194, W, 56, '', SMALL, MUTED)
        label('saved_empty', PAD, 262, W, 44, 'No saved trees yet.', NORMAL, FAINT)
        for i in range(SAVED):
            with frame(f'saved_{i}_row', PAD, 254 + 108 * i, W, 108, hidden=True):
                # The code moves both apart for a name that takes two lines (TabSizes.WrapsName).
                label(f'saved_{i}_name', 0, 20, W - 266, 38, '', NORMAL, TEXT)
                label(f'saved_{i}_info', 0, 58, W - 266, 28, '', SMALL, FAINT)
                button(f'saved_{i}_load', W - 254, 28, 116, 52, 'Load')
                button(f'saved_{i}_delete', W - 130, 28, 130, 52, 'Delete')
                line(f'saved_{i}_line', 0, 106, W, 2, LINE)
        pager('saved', S)


def tab(R, I, M, S, name):
    assert I + M + S + 2 * GAP == R
    with block('Frame', 'sa_tab_root', 6, 6, R, H, 'mouse_enabled = true;', 'propagate_properties = false;'):
        choose(I)
        apply(I)
        preview(I + GAP, M)
        saved(I + M + 2 * GAP, S)
    text = ('// Smart Atlas - the tab inside All The Commands, loaded into the tab\'s page with IUiService.CreateWindowInto.\n'
            '// Generated by tools/gen_ui.py: edit that, not this file.\n\n<DEFINITIONS>\n' + '\n'.join(out) + '\n')
    (DIR / f'SmartAtlasTab{name}.ui').write_bytes(b'\xff\xfe' + text.replace('\n', '\r\n').encode('utf-16-le'))
    out.clear()


for name, sizes in LAYOUTS.items():
    tab(*sizes, name)
