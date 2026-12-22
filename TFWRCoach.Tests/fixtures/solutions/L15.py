requests = []

def set_ground_for(entity):
    needs_soil = (entity == Entities.Carrot or
                  entity == Entities.Pumpkin or
                  entity == Entities.Sunflower or
                  entity == Entities.Cactus)
    if needs_soil:
        if get_ground_type() == Grounds.Grassland:
            till()
    else:
        if get_ground_type() == Grounds.Soil:
            till()

def note_companion():
    result = get_companion()
    if result != None:
        entity, (x, y) = result
        requests.append((entity, x, y))

def fulfill_here():
    i = 0
    while i < len(requests):
        entity, x, y = requests[i]
        if get_pos_x() == x and get_pos_y() == y:
            set_ground_for(entity)
            plant(entity)
            requests.pop(i)
        else:
            i += 1

size = get_world_size()

while True:
    for x in range(size):
        for y in range(size):
            if can_harvest():
                harvest()

            set_ground_for(Entities.Carrot)
            if get_entity_type() == None:
                plant(Entities.Carrot)

            note_companion()
            fulfill_here()
            move(North)
        move(East)
