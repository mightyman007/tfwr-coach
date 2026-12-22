directions = [North, East, South, West]
size = get_world_size()

while True:
    for x in range(size):
        for y in range(size):
            if can_harvest():
                harvest()
            move(North)
        move(East)
