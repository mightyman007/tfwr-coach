# ============================================================
# The Farmer Was Replaced - complete beginner-course solution
# Single drone, reliable, farming-tree automation.
# Prerequisites: Loops, Variables, Operators, Senses, Functions,
# Lists, Dictionaries, Costs, and Auto_Unlock bought once via the UI.
# ============================================================

# ---------- optional completion target ----------
# Interleaves capability and throughput. Adjust freely.
TARGETS = [
    Unlocks.Speed,
    Unlocks.Plant,
    Unlocks.Carrots,
    Unlocks.Speed,
    Unlocks.Watering,
    Unlocks.Trees,
    Unlocks.Speed,
    Unlocks.Expand,
    Unlocks.Expand,
    Unlocks.Lists,
    Unlocks.Pumpkins,
    Unlocks.Fertilizer,
    Unlocks.Sunflowers,
    Unlocks.Cactus,
    # Endgame extensions. Uncomment these once you have the maze/dino economy:
    # Unlocks.Mazes,
    # Unlocks.Megafarm,
    # Unlocks.Dinosaurs,
    # Unlocks.Polyculture,
    # Unlocks.Leaderboard,
    Unlocks.Speed,
    Unlocks.Speed,
    Unlocks.Fertilizer,
    Unlocks.Fertilizer,
    Unlocks.Fertilizer
]

# ---------- shared helpers ----------
def goto(x, y):
    while get_pos_x() < x:
        move(East)
    while get_pos_x() > x:
        move(West)
    while get_pos_y() < y:
        move(North)
    while get_pos_y() > y:
        move(South)

def is_soil_crop(entity):
    return (entity == Entities.Carrot or
            entity == Entities.Pumpkin or
            entity == Entities.Sunflower or
            entity == Entities.Cactus)

def set_ground_for(entity):
    if is_soil_crop(entity):
        if get_ground_type() == Grounds.Grassland:
            till()
    else:
        if get_ground_type() == Grounds.Soil:
            till()

# ---------- mixed hay / wood / carrot farm ----------
def farm_pass():
    size = get_world_size()
    for x in range(size):
        for y in range(size):
            if can_harvest():
                harvest()

            tile = (get_pos_x() + get_pos_y()) % 3
            if tile == 0:
                set_ground_for(Entities.Bush)
                if get_entity_type() == None:
                    plant(Entities.Bush)
            elif tile == 1:
                if num_unlocked(Unlocks.Carrots) > 0:
                    set_ground_for(Entities.Carrot)
                    if get_entity_type() == None:
                        plant(Entities.Carrot)
                else:
                    if get_entity_type() == None:
                        plant(Entities.Grass)
            else:
                set_ground_for(Entities.Grass)
                if get_entity_type() == None:
                    plant(Entities.Grass)

            move(North)
        move(East)

# ---------- pumpkin farm ----------
def pumpkin_pass():
    goto(0, 0)
    for x in range(3):
        for y in range(3):
            set_ground_for(Entities.Pumpkin)
            if get_entity_type() == None or get_entity_type() == Entities.Dead_Pumpkin:
                plant(Entities.Pumpkin)
            move(North)
        move(East)
    goto(0, 0)

    while measure() == None or measure() < 9:
        for x in range(3):
            for y in range(3):
                if get_entity_type() == Entities.Dead_Pumpkin:
                    plant(Entities.Pumpkin)
                move(North)
            move(East)
        goto(0, 0)

    harvest()

# ---------- sunflower farm ----------
def sunflower_pass():
    size = get_world_size()
    for x in range(size):
        for y in range(size):
            set_ground_for(Entities.Sunflower)
            if get_entity_type() == None:
                plant(Entities.Sunflower)
            if measure() != None and measure() != 15:
                harvest()
            elif can_harvest():
                harvest()
            move(North)
        move(East)

# ---------- cactus farm (unsorted, reliable) ----------
def cactus_all_ready():
    size = get_world_size()
    ready = True
    for x in range(size):
        for y in range(size):
            if not can_harvest():
                ready = False
            move(North)
        move(East)
    return ready

def cactus_pass():
    size = get_world_size()
    for x in range(size):
        for y in range(size):
            set_ground_for(Entities.Cactus)
            if get_entity_type() == None:
                plant(Entities.Cactus)
            move(North)
        move(East)

    while not cactus_all_ready():
        pass

    for x in range(size):
        for y in range(size):
            if can_harvest():
                harvest()
            move(North)
        move(East)

# ---------- maze farm ----------
def make_maze():
    plant(Entities.Bush)
    amount = get_world_size() * 2 ** (num_unlocked(Unlocks.Mazes) - 1)
    use_item(Items.Weird_Substance, amount)

def maze_pass():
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

    make_maze()
    heading = North
    while get_entity_type() != Entities.Treasure:
        for candidate in [right_of(heading), heading, left_of(heading), opposite(heading)]:
            if can_move(candidate):
                move(candidate)
                heading = candidate
                break
    harvest()

# ---------- dinosaur bone farm ----------
def clear_and_move(direction):
    if not move(direction):
        if can_harvest():
            harvest()
        move(direction)

def bone_pass():
    change_hat(Hats.Dinosaur_Hat)
    size = get_world_size()
    for x in range(size):
        for y in range(size):
            clear_and_move(North)
        clear_and_move(East)
        for y in range(size):
            clear_and_move(South)
        clear_and_move(East)
    change_hat(Hats.Straw_Hat)

# ---------- unlock engine ----------
def farm_until(item, target):
    while num_items(item) < target:
        if item == Items.Hay or item == Items.Wood or item == Items.Carrot:
            farm_pass()
        elif item == Items.Pumpkin:
            pumpkin_pass()
        elif item == Items.Power:
            sunflower_pass()
        elif item == Items.Cactus:
            cactus_pass()
        elif item == Items.Gold:
            maze_pass()
        elif item == Items.Bone:
            bone_pass()
        else:
            farm_pass()

def unlock_tech(tech):
    while True:
        cost = get_cost(tech)
        if cost == None:
            return
        for item in cost:
            farm_until(item, cost[item])
        if unlock(tech):
            return

# ---------- 1x1 bootstrap ----------
def bootstrap():
    # A fresh farming reset starts on one tile with movement locked.
    # Harvest hay, buy Expand (30 hay), then Plant (50 hay).
    while num_unlocked(Unlocks.Expand) == 0:
        if num_items(Items.Hay) < 30:
            harvest()
        else:
            unlock(Unlocks.Expand)

    while num_unlocked(Unlocks.Plant) == 0:
        if num_items(Items.Hay) < 50:
            harvest()
        else:
            unlock(Unlocks.Plant)

# ---------- main ----------
bootstrap()

for tech in TARGETS:
    unlock_tech(tech)

while True:
    farm_pass()
