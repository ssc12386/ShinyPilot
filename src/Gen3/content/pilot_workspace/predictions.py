"""Filter the rows already produced by a wild or static hunt, keeping their original ids."""
from operator import eq, ge, le


def matching_indices(owner, gui):
    from i18n import L
    from rng.pokemon import STATS

    # Validate using the same limits as a new search. Read Tk only once per field.
    limit = gui.parse_frames(owner.max_wait.get())
    shiny = owner.shiny.get()
    gender = {'♂': 'M', '♀': 'F'}.get(owner.gender.get()[-1:])
    nature = owner.nature.get()
    natures = () if nature == L('任意', 'Any') else nature.split()
    ability = gui.abilities.selected(owner)
    species = None if owner.tools.static else owner.selected_species()
    letter = None
    if isinstance(species, tuple):
        # Tanoby Chambers list slot groups, but the predicted row has the letter.
        species = 201
        letter = owner.sp_var.get().replace('（','(').split('(')[-1].rstrip(')）')
    rules = [(STATS.index(stat), (eq,ge,le)[op], value)
             for stat,op,value in owner.ivs.rules()]

    def matches(row):
        if row['wait'] > limit or (shiny and not row['shiny']):
            return False
        if species is not None and row.get('species_id') != species:
            return False
        if letter is not None and row.get('letter') != letter:
            return False
        if gender and row.get('gender') != gender:
            return False
        if natures and row['nature'] not in natures:
            return False
        if ability and row.get('ability_id') != ability:
            return False
        # One complete IV outcome must satisfy every condition.
        return not rules or any(all(test(values[i], value) for i,test,value in rules)
                                for values in row.get('iv_options') or (row['ivs'],))

    return tuple(i for i,row in enumerate(owner.rows) if matches(row))


def display(owner, indices):
    """Change only the Treeview membership, never the execution data or snapshot."""
    tree, tools = owner.tree, owner.tools
    selected = tree.selection()
    if selected:
        tree.selection_remove(*selected)
    tree.focus('')
    tools.visible = indices
    tree.set_children('', *tools.indices())
    tree.yview_moveto(0)
    if tools.best is not None:
        old = str(tools.best)
        if 'recommended' in tree.item(old, 'tags'):
            tree.item(old, tags=('a' if tools.best % 2 == 0 else 'b',))
    tools.best = None
    tools.summary.config(text='')
    # The rows are in frame order. A hidden shiny must not remain the recommendation.
    for i in tools.indices():
        row = owner.rows[i]
        if (row['shiny'] and not row.get('unavailable')
                and not (row.get('snapshot') or {}).get('error')
                and 'unavailable' not in tree.item(str(i), 'tags')):
            tools.insert(i, row)
            break
