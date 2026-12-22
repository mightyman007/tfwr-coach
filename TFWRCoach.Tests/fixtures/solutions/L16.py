def right_of(d):
    if d == North:
        return East
    if d == East:
        return South
    if d == South:
        return West
    return North

def left_of(d):
    if d == North:
        return West
    if d == West:
        return South
    if d == South:
        return East
    return North

def opposite(d):
    if d == North:
        return South
    if d == South:
        return North
    if d == East:
        return West
    return East

def make_maze():
    plant(Entities.Bush)
    amount = get_world_size() * 2 ** (num_unlocked(Unlocks.Mazes) - 1)
    use_item(Items.Weird_Substance, amount)

def solve_maze():
    heading = North
    while get_entity_type() != Entities.Treasure:
        for candidate in [right_of(heading), heading, left_of(heading), opposite(heading)]:
            if can_move(candidate):
                move(candidate)
                heading = candidate
                break
    harvest()

while True:
    make_maze()
    solve_maze()

print(measure())
