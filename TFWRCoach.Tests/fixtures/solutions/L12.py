def plant_patch(n):
    start_x = get_pos_x()
    start_y = get_pos_y()

    for x in range(n):
        for y in range(n):
            if get_ground_type() == Grounds.Grassland:
                till()
            if get_entity_type() == None or get_entity_type() == Entities.Dead_Pumpkin:
                plant(Entities.Pumpkin)
            move(North)
        move(East)

    # Walk back to the patch's starting tile.
    while get_pos_x() != start_x:
        move(West)
    while get_pos_y() != start_y:
        move(South)

plant_patch(3)

while True:
    if measure() != None and measure() >= 9:
        harvest()
        plant_patch(3)
