using UnityEngine;
using UnityEngine.InputSystem;

public class Player : MonoBehaviour
{
    public CharacterController Controller;
    public Camera Camera;
    public float PlayerSpeed = 5f;
    public float JumpHeight = 2f;
    public float GravityStrength = -9.81f;
    public InputActionReference MoveAction;
    public InputActionReference JumpAction;
    private bool isGrounded;
    private Vector3 velocity;

    private void OnEnable()
    {
        MoveAction.action.Enable();
        JumpAction.action.Enable();
    }

    private void OnDisable()
    {
        MoveAction.action.Disable();
        JumpAction.action.Disable();
    }

    // Update is called once per frame
    void Update()
    {
        isGrounded = Controller.isGrounded;

        if (isGrounded)
        {
            if(velocity.y < -2f)
            {
                velocity.y = -2f;
            }
        }

        Vector2 input = MoveAction.action.ReadValue<Vector2>();
        Vector3 move = new Vector3(input.x, 0, input.y);
        move = Vector3.ClampMagnitude(move, 1f);

        if(move != Vector3.zero)
        {
            transform.forward = move;
        }

        if(isGrounded && JumpAction.action.WasPressedThisFrame())
        {
            velocity.y = Mathf.Sqrt(JumpHeight * -2f * GravityStrength);
        }

        velocity.y += GravityStrength * Time.deltaTime;

        Vector3 finalMove = move * PlayerSpeed + Vector3.up * velocity.y;
        Controller.Move(finalMove * Time.deltaTime);
    }
}
