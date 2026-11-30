using UnityEngine;
public class PlayerStateMachine 
{
    public PlayerState currentState { get; private set; }

    public void Initialize(PlayerState InitialState)
    {
        currentState = InitialState;
        currentState.OnEnter();
    }

    public void ChangeState(PlayerState nextState)
    {
        //--> Ignore null and self transitions.
        //    Re-entering the same state ran OnExit + OnEnter again, which re-consumed
        //    resources in the Skill state (and re-entered Fall every frame while airborne).
        if (nextState == null || nextState == currentState) return;

        currentState.OnExit();
        currentState = nextState;
        currentState.OnEnter();
    }

    public void Update()
    {
        currentState?.OnUpdate();
    }

    public void FixedUpdate()
    {
        currentState?.OnFixedUpdate();
    }
}
