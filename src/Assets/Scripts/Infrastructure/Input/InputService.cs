using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace Infrastructure.Input
{
  public interface IInputService
  {
    void Enable();
    void Disable();
    bool IsDisable { get; }
    
    bool IsMoving { get; }
    Vector2 MoveVector { get; }
    event Action<Vector2> OnMove;
    
    bool IsSprinting { get; }
    event Action<bool> OnSprint;
  }

  public sealed class InputService : IInputService, IInitializable, IDisposable
  {
    private InputSystem_Actions _input;

    public bool IsDisable { get; private set; }
    
    public bool IsMoving { get; private set; }
    public Vector2 MoveVector { get; private set; }
    public event Action<Vector2> OnMove;
    
    public bool IsSprinting { get; private set; }
    public event Action<bool> OnSprint;
    
    public void Initialize()
    {
      _input = new InputSystem_Actions();
      _input.Player.Move.performed += OnMovePerformed;
      _input.Player.Move.canceled += OnMoveCanceled;
      _input.Player.Sprint.performed += OnSpringPerformed;
    }

    private void OnSpringPerformed(InputAction.CallbackContext obj)
    {
      IsSprinting = !IsSprinting;
      OnSprint?.Invoke(IsSprinting);
    }

    private void OnMoveCanceled(InputAction.CallbackContext obj)
    {
      IsMoving = false;
      MoveVector = Vector2.zero;
      OnMove?.Invoke(Vector2.zero);
    }

    private void OnMovePerformed(InputAction.CallbackContext obj)
    {
      IsMoving = true;
      MoveVector = obj.ReadValue<Vector2>();
      OnMove?.Invoke(MoveVector);
    }

    public void Enable()
    {
      _input.Enable();
      IsDisable = false;
    }

    public void Disable()
    {
      _input.Disable();
      IsDisable = true;
    }
    
    public void Dispose()
    {
      _input.Player.Move.performed -= OnMovePerformed;
      _input.Player.Move.canceled -= OnMoveCanceled;
      _input.Player.Sprint.performed -= OnSpringPerformed;
      _input?.Dispose();
    }
  }
}