using EitherWay;
using FluentAssertions;
using Moq;
using Volterp.Application.DTOs;
using Volterp.Application.DTOs.UserDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

public class UserServiceTests
{
    [Fact]
    public async Task CreateAsync_WithDuplicateUsername_ReturnsLeft()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();
        var mockPasswordHasher = new Mock<Volterp.Application.Interfaces.IPasswordHasher>();

        mockUsersRepo.Setup(r => r.ExistsByUsernameAsync("existinguser", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        var service = new UserService(mockUnitOfWork.Object, mockPasswordHasher.Object, Mock.Of<ICurrentUserService>(), Codes().Object);
        var request = new CreateUserDto("existinguser", "password123", "test@example.com", "Test User", [UserRole.Vendedor]);

        // ACT
        var result = await service.CreateAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto>.Left>();
        var error = ((Either<Error, UserDto>.Left)result).Value;
        error.Message.Should().Be("username already exists");
    }

    [Fact]
    public async Task CreateAsync_WithValidInput_PasswordIsHashed()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();
        var mockCodes = new Mock<ICodeGeneratorService>();
        var mockPasswordHasher = new Mock<Volterp.Application.Interfaces.IPasswordHasher>();

        mockUsersRepo.Setup(r => r.ExistsByUsernameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUsersRepo.Setup(r => r.AddUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User u, CancellationToken ct) => u);
        mockCodes.Setup(c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Usu-001");
        mockPasswordHasher.Setup(h => h.Hash(It.IsAny<string>()))
            .Returns("$2a$12$LQv3c1yqBWVHxkd0LHAkCOYz6TtxMQJqhN8/X4.G4j-hpFGqAZa8O");
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new UserService(mockUnitOfWork.Object, mockPasswordHasher.Object, Mock.Of<ICurrentUserService>(), mockCodes.Object);
        var request = new CreateUserDto("newuser", "plainpassword", "test@example.com", "Test User", [UserRole.Vendedor]);

        // ACT
        var result = await service.CreateAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT - verify password hasher was called with the plain password
        mockPasswordHasher.Verify(
            h => h.Hash("plainpassword"),
            Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WithoutCode_UsesTheGeneratedCode()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();
        var mockCodes = new Mock<ICodeGeneratorService>();
        var mockPasswordHasher = new Mock<IPasswordHasher>();

        mockUsersRepo.Setup(r => r.ExistsByUsernameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUsersRepo.Setup(r => r.AddUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User u, CancellationToken ct) => u);
        mockCodes.Setup(c => c.NextAsync(Guid7TestValues.CompanyA, CodeEntityType.User, It.IsAny<CancellationToken>()))
            .ReturnsAsync("Usu-001");
        mockPasswordHasher.Setup(h => h.Hash(It.IsAny<string>())).Returns("hash");
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new UserService(mockUnitOfWork.Object, mockPasswordHasher.Object, Mock.Of<ICurrentUserService>(), mockCodes.Object);
        var request = new CreateUserDto("newuser", "plainpassword", "test@example.com", "Test User", [UserRole.Vendedor]);

        // ACT
        var result = await service.CreateAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto>.Right>();
        var dto = ((Either<Error, UserDto>.Right)result).Value;
        dto.Code.Should().Be("Usu-001");
        mockCodes.Verify(
            c => c.NextAsync(Guid7TestValues.CompanyA, CodeEntityType.User, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WithUserCode_KeepsTheUserCode()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();
        var mockCodes = new Mock<ICodeGeneratorService>();
        var mockPasswordHasher = new Mock<IPasswordHasher>();

        mockUsersRepo.Setup(r => r.ExistsByUsernameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUsersRepo.Setup(r => r.ExistsCodeAsync(Guid7TestValues.CompanyA, "LEGACY-42", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUsersRepo.Setup(r => r.AddUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User u, CancellationToken ct) => u);
        mockCodes.Setup(c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Usu-001");
        mockPasswordHasher.Setup(h => h.Hash(It.IsAny<string>())).Returns("hash");
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new UserService(mockUnitOfWork.Object, mockPasswordHasher.Object, Mock.Of<ICurrentUserService>(), mockCodes.Object);
        var request = new CreateUserDto("newuser", "plainpassword", "test@example.com", "Test User", [UserRole.Vendedor])
        {
            Code = "LEGACY-42"
        };

        // ACT
        var result = await service.CreateAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto>.Right>();
        var dto = ((Either<Error, UserDto>.Right)result).Value;
        dto.Code.Should().Be("LEGACY-42");
        mockCodes.Verify(
            c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithPaddedCode_TrimsItBeforeUsingIt()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();
        var mockCodes = new Mock<ICodeGeneratorService>();
        var mockPasswordHasher = new Mock<IPasswordHasher>();

        mockUsersRepo.Setup(r => r.ExistsByUsernameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUsersRepo.Setup(r => r.ExistsCodeAsync(Guid7TestValues.CompanyA, "LEGACY-7", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUsersRepo.Setup(r => r.AddUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User u, CancellationToken ct) => u);
        mockCodes.Setup(c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Usu-001");
        mockPasswordHasher.Setup(h => h.Hash(It.IsAny<string>())).Returns("hash");
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new UserService(mockUnitOfWork.Object, mockPasswordHasher.Object, Mock.Of<ICurrentUserService>(), mockCodes.Object);
        var request = new CreateUserDto("newuser", "plainpassword", "test@example.com", "Test User", [UserRole.Vendedor])
        {
            Code = "  LEGACY-7  "
        };

        // ACT
        var result = await service.CreateAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto>.Right>();
        var dto = ((Either<Error, UserDto>.Right)result).Value;
        dto.Code.Should().Be("LEGACY-7");
    }

    [Fact]
    public async Task CreateAsync_WithDuplicateCode_ReturnsCodeAlreadyInUseError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();
        var mockCodes = new Mock<ICodeGeneratorService>();
        var mockPasswordHasher = new Mock<IPasswordHasher>();

        mockUsersRepo.Setup(r => r.ExistsByUsernameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUsersRepo.Setup(r => r.ExistsCodeAsync(Guid7TestValues.CompanyA, "DUP-1", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        mockUsersRepo.Setup(r => r.AddUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User u, CancellationToken ct) => u);
        mockCodes.Setup(c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Usu-001");
        mockPasswordHasher.Setup(h => h.Hash(It.IsAny<string>())).Returns("hash");
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new UserService(mockUnitOfWork.Object, mockPasswordHasher.Object, Mock.Of<ICurrentUserService>(), mockCodes.Object);
        var request = new CreateUserDto("newuser", "plainpassword", "test@example.com", "Test User", [UserRole.Vendedor])
        {
            Code = "DUP-1"
        };

        // ACT
        var result = await service.CreateAsync(request, companyId: Guid7TestValues.CompanyA, userId: Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto>.Left>();
        var error = ((Either<Error, UserDto>.Left)result).Value;
        error.Message.Should().Be("The code is already in use.");
        mockUsersRepo.Verify(r => r.AddUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WithNewCode_AssignsTheNewCode()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        var user = new User
        {
            Id = Guid7TestValues.UserA, Username = "testuser", Email = "old@test.com",
            FullName = "Old Name", 
            CompanyId = Guid7TestValues.CompanyA, IsActive = true, Code = "Usu-001"
        };

        mockUsersRepo.Setup(r => r.GetUserByIdAsync(Guid7TestValues.UserA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        mockUsersRepo.Setup(r => r.ExistsCodeAsync(Guid7TestValues.CompanyA, "LEGACY-9", Guid7TestValues.UserA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUsersRepo.Setup(r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);
        var request = new UserWithPasswordHashDto
        {
            Id = Guid7TestValues.UserA, Username = "testuser", Email = "new@test.com",
            FullName = "New Name", 
            IsActive = true, CompanyId = Guid7TestValues.CompanyA, PasswordHash = user.PasswordHash,
            Code = "LEGACY-9"
        };

        // ACT
        var result = await service.UpdateAsync(Guid7TestValues.UserA, request, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto>.Right>();
        user.Code.Should().Be("LEGACY-9");
        mockUsersRepo.Verify(r => r.UpdateUserAsync(user, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_WithoutCode_KeepsTheCurrentCode()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        var user = new User
        {
            Id = Guid7TestValues.UserA, Username = "testuser", Email = "old@test.com",
            FullName = "Old Name", 
            CompanyId = Guid7TestValues.CompanyA, IsActive = true, Code = "Usu-001"
        };

        mockUsersRepo.Setup(r => r.GetUserByIdAsync(Guid7TestValues.UserA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        mockUsersRepo.Setup(r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);
        var request = new UserWithPasswordHashDto
        {
            Id = Guid7TestValues.UserA, Username = "testuser", Email = "new@test.com",
            FullName = "New Name", 
            IsActive = true, CompanyId = Guid7TestValues.CompanyA, PasswordHash = user.PasswordHash
        };

        // ACT
        var result = await service.UpdateAsync(Guid7TestValues.UserA, request, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto>.Right>();
        user.Code.Should().Be("Usu-001");
    }

    [Fact]
    public async Task UpdateAsync_WithDuplicateCode_ReturnsCodeAlreadyInUseError()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        var user = new User
        {
            Id = Guid7TestValues.UserA, Username = "testuser", Email = "old@test.com",
            FullName = "Old Name", 
            CompanyId = Guid7TestValues.CompanyA, IsActive = true, Code = "Usu-001"
        };

        mockUsersRepo.Setup(r => r.GetUserByIdAsync(Guid7TestValues.UserA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        mockUsersRepo.Setup(r => r.ExistsCodeAsync(Guid7TestValues.CompanyA, "DUP-1", Guid7TestValues.UserA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        mockUsersRepo.Setup(r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);
        var request = new UserWithPasswordHashDto
        {
            Id = Guid7TestValues.UserA, Username = "testuser", Email = "new@test.com",
            FullName = "New Name", 
            IsActive = true, CompanyId = Guid7TestValues.CompanyA, PasswordHash = user.PasswordHash,
            Code = "DUP-1"
        };

        // ACT
        var result = await service.UpdateAsync(Guid7TestValues.UserA, request, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto>.Left>();
        var error = ((Either<Error, UserDto>.Left)result).Value;
        error.Message.Should().Be("The code is already in use.");
        mockUsersRepo.Verify(r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsPagedResult()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        var users = new PagedResult<User>
        {
            Items = new List<User>
            {
                new() { Id = Guid7TestValues.UserA, Username = "user1", Email = "user1@test.com", FullName = "User One", CompanyId = Guid7TestValues.CompanyA, IsActive = true },
                new() { Id = Guid.NewGuid(), Username = "user2", Email = "user2@test.com", FullName = "User Two", CompanyId = Guid7TestValues.CompanyA, IsActive = true }
            },
            PageNumber = 1,
            PageSize = 10,
            RowCount = 2,
            PageCount = 1
        };

        mockUsersRepo.Setup(r => r.GetAllAsync(1, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(users);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<Volterp.Application.Interfaces.IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);

        // ACT
        var result = await service.GetAllAsync(1, 10);

        // ASSERT
        result.Items.Should().HaveCount(2);
        result.RowCount.Should().Be(2);
    }

    [Fact]
    public async Task GetByIdAsync_WhenFound_ReturnsUserDto()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        var user = new User
        {
            Id = Guid7TestValues.UserA, Username = "testuser", Email = "test@test.com",
            FullName = "Test User", 
            CompanyId = Guid7TestValues.CompanyA, IsActive = true
        };

        mockUsersRepo.Setup(r => r.GetUserByIdAsync(Guid7TestValues.UserA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<Volterp.Application.Interfaces.IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);

        // ACT
        var result = await service.GetByIdAsync(Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto?>.Right>();
        var dto = ((Either<Error, UserDto?>.Right)result).Value;
        dto!.Username.Should().Be("testuser");
    }

    [Fact]
    public async Task GetByIdAsync_WhenNotFound_ReturnsLeft()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        mockUsersRepo.Setup(r => r.GetUserByIdAsync(Guid.NewGuid(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<Volterp.Application.Interfaces.IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);

        // ACT
        var result = await service.GetByIdAsync(Guid.NewGuid());

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto?>.Left>();
        var error = ((Either<Error, UserDto?>.Left)result).Value;
        error.Message.Should().Be("user not found");
    }

    [Fact]
    public async Task UpdateAsync_WhenUserNotFound_ReturnsLeft()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        mockUsersRepo.Setup(r => r.GetUserByIdAsync(Guid.NewGuid(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<Volterp.Application.Interfaces.IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);
        var request = new UserWithPasswordHashDto
        {
            Id = Guid.NewGuid(), Username = "updated", Email = "updated@test.com",
            FullName = "Updated User", 
            IsActive = true, CompanyId = Guid7TestValues.CompanyA, PasswordHash = "hash"
        };

        // ACT
        var result = await service.UpdateAsync(Guid.NewGuid(), request, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto>.Left>();
        var error = ((Either<Error, UserDto>.Left)result).Value;
        error.Message.Should().Be("user not found");
    }

    [Fact]
    public async Task UpdateAsync_WithValidInput_UpdatesUser()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        var user = new User
        {
            Id = Guid7TestValues.UserA, Username = "testuser", Email = "old@test.com",
            FullName = "Old Name", 
            CompanyId = Guid7TestValues.CompanyA, IsActive = true
        };

        mockUsersRepo.Setup(r => r.GetUserByIdAsync(Guid7TestValues.UserA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        mockUsersRepo.Setup(r => r.UpdateUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<Volterp.Application.Interfaces.IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);
        var request = new UserWithPasswordHashDto
        {
            Id = Guid7TestValues.UserA, Username = "testuser", Email = "new@test.com",
            FullName = "New Name", 
            IsActive = true, CompanyId = Guid7TestValues.CompanyA, PasswordHash = user.PasswordHash
        };

        // ACT
        var result = await service.UpdateAsync(Guid7TestValues.UserA, request, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto>.Right>();
        user.Email.Should().Be("new@test.com");
        user.FullName.Should().Be("New Name");
        mockUsersRepo.Verify(r => r.UpdateUserAsync(user, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_WhenUserNotFound_ReturnsLeft()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        mockUsersRepo.Setup(r => r.GetUserByIdAsync(Guid.NewGuid(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<Volterp.Application.Interfaces.IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);

        // ACT
        var result = await service.DeleteAsync(Guid.NewGuid());

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Left>();
        var error = ((Either<Error, Unit>.Left)result).Value;
        error.Message.Should().Be("user not found");
    }

    [Fact]
    public async Task DeleteAsync_WhenUserFound_CallsDelete()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        var user = new User
        {
            Id = Guid7TestValues.UserA, Username = "testuser", Email = "test@test.com",
            FullName = "Test User", 
            CompanyId = Guid7TestValues.CompanyA, IsActive = true
        };

        mockUsersRepo.Setup(r => r.GetUserByIdAsync(Guid7TestValues.UserA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        mockUsersRepo.Setup(r => r.DeleteUserAsync(Guid7TestValues.UserA, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<Volterp.Application.Interfaces.IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);

        // ACT
        var result = await service.DeleteAsync(Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Right>();
        mockUsersRepo.Verify(r => r.DeleteUserAsync(Guid7TestValues.UserA, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetByEmailAsync_WhenFound_ReturnsUserDto()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        var user = new User
        {
            Id = Guid7TestValues.UserA, Username = "testuser", Email = "test@test.com",
            FullName = "Test User", 
            CompanyId = Guid7TestValues.CompanyA, IsActive = true
        };

        mockUsersRepo.Setup(r => r.GetByUserByEmailAsync("test@test.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<Volterp.Application.Interfaces.IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);

        // ACT
        var result = await service.GetByEmailAsync("test@test.com");

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto?>.Right>();
        var dto = ((Either<Error, UserDto?>.Right)result).Value;
        dto!.Email.Should().Be("test@test.com");
    }

    [Fact]
    public async Task GetByEmailAsync_WhenNotFound_ReturnsLeft()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        mockUsersRepo.Setup(r => r.GetByUserByEmailAsync("notfound@test.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<Volterp.Application.Interfaces.IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);

        // ACT
        var result = await service.GetByEmailAsync("notfound@test.com");

        // ASSERT
        result.Should().BeOfType<Either<Error, UserDto?>.Left>();
        var error = ((Either<Error, UserDto?>.Left)result).Value;
        error.Message.Should().Be("user not found");
    }

    [Fact]
    public async Task GetForAuthenticationAsync_WhenFound_ReturnsUserWithPasswordHashDto()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        var user = new User
        {
            Id = Guid7TestValues.UserA, Username = "testuser", Email = "test@test.com",
            FullName = "Test User", 
            CompanyId = Guid7TestValues.CompanyA, IsActive = true, PasswordHash = "somehash"
        };

        mockUsersRepo.Setup(r => r.GetForAuthenticationAsync("testuser", It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<Volterp.Application.Interfaces.IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);

        // ACT
        var result = await service.GetForAuthenticationAsync("testuser");

        // ASSERT
        result.Should().BeOfType<Either<Error, UserWithPasswordHashDto?>.Right>();
        var dto = ((Either<Error, UserWithPasswordHashDto?>.Right)result).Value;
        dto!.Username.Should().Be("testuser");
        dto.PasswordHash.Should().Be("somehash");
    }

    [Fact]
    public async Task GetForAuthenticationAsync_WhenNotFound_ReturnsLeft()
    {
        // ARRANGE
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockUsersRepo = new Mock<IUserRepository>();

        mockUsersRepo.Setup(r => r.GetForAuthenticationAsync("notfound", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        mockUnitOfWork.Setup(u => u.Users).Returns(mockUsersRepo.Object);

        var service = new UserService(mockUnitOfWork.Object, Mock.Of<IPasswordHasher>(), Mock.Of<ICurrentUserService>(), Codes().Object);

        // ACT
        var result = await service.GetForAuthenticationAsync("notfound");

        // ASSERT
        result.Should().BeOfType<Either<Error, UserWithPasswordHashDto?>.Left>();
        var error = ((Either<Error, UserWithPasswordHashDto?>.Left)result).Value;
        error.Message.Should().Be("user not found");
    }

    // The journal and the code generator are collaborators of the service:
    // the tests that do not care about them get a stub that answers.
    private static Mock<IJournalEntryStagerService> Stager()
    {
        var stager = new Mock<IJournalEntryStagerService>();
        stager
            .Setup(s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(),
                It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, JournalEntry>.ToRight(new JournalEntry
            {
                Id = Guid.NewGuid(),
                Source = JournalSource.Sale
            }));
        stager
            .Setup(s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(),
                It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, JournalEntry>.ToRight(new JournalEntry { Id = Guid.NewGuid() }));
        return stager;
    }

    private static Mock<ICodeGeneratorService> Codes()
    {
        var codes = new Mock<ICodeGeneratorService>();
        codes.Setup(c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Vent-001");
        return codes;
    }
}
