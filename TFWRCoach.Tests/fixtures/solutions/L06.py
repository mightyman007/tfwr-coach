while True:
    if can_harvest():
        harvest()
    elif get_entity_type() == Entities.Bush:
        do_a_flip()
    else:
        pet_the_piggy()
