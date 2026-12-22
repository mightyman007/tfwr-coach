def mixed_farm_pass():
    size = get_world_size()
    for x in range(size):
        for y in range(size):
            if can_harvest():
                harvest()

            tile = (get_pos_x() + get_pos_y()) % 3
            if tile == 0:
                if get_entity_type() == None:
                    plant(Entities.Bush)
            elif tile == 1:
                if get_ground_type() == Grounds.Grassland:
                    till()
                if get_entity_type() == None:
                    plant(Entities.Carrot)
            else:
                if get_entity_type() == None:
                    plant(Entities.Grass)

            move(North)
        move(East)

def farm_until(item, target):
    while num_items(item) < target:
        mixed_farm_pass()

def unlock_tech(tech):
    cost = get_cost(tech)
    for item in cost:
        farm_until(item, cost[item])
    if not unlock(tech):
        unlock_tech(tech)

targets = [
    Unlocks.Speed,
    Unlocks.Plant,
    Unlocks.Carrots,
    Unlocks.Watering,
    Unlocks.Trees,
    Unlocks.Expand,
    Unlocks.Lists,
    Unlocks.Pumpkins,
    Unlocks.Fertilizer,
    Unlocks.Sunflowers,
    Unlocks.Cactus,
    Unlocks.Megafarm,
    Unlocks.Mazes,
    Unlocks.Dinosaurs,
    Unlocks.Polyculture,
    Unlocks.Leaderboard
]

for tech in targets:
    if num_unlocked(tech) == 0:
        unlock_tech(tech)
