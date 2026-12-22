def clear_and_move(direction):
    if not move(direction):
        if can_harvest():
            harvest()
        move(direction)

change_hat(Hats.Dinosaur_Hat)

size = get_world_size()

while True:
    for x in range(size):
        for y in range(size):
            clear_and_move(North)
        clear_and_move(East)
        for y in range(size):
            clear_and_move(South)
        clear_and_move(East)

print(measure())
