MAX_PETALS = 15
size = get_world_size()

while True:
    for x in range(size):
        for y in range(size):
            if get_ground_type() == Grounds.Grassland:
                till()

            if get_entity_type() == None:
                plant(Entities.Sunflower)

            if measure() != None and measure() != MAX_PETALS:
                harvest()
            elif can_harvest():
                harvest()

            move(North)
        move(East)
