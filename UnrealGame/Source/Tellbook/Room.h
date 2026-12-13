#pragma once
#include "CoreMinimal.h"
#include "GameFramework/GameModeBase.h"
#include "Blueprint/UserWidget.h"
#include "Components/Button.h"
#include "Dom/JsonObject.h"
#include "Room.generated.h"

class UStaticMesh;
class UStaticMeshComponent;
class UMaterialInstanceDynamic;
class USceneComponent;

UCLASS()
class UTellbookButton : public UButton {
    GENERATED_BODY()
public:
    FString Key;
    TFunction<void(const FString&)> Handler;
    UFUNCTION() void Press(){if(Handler)Handler(Key);}
};

UCLASS()
class URoomPanel : public UUserWidget {
    GENERATED_BODY()
public:
    virtual TSharedRef<SWidget> RebuildWidget() override;
    void Build(class ARoomMode* Room);
    UPROPERTY() class UVerticalBox* Box;
    UPROPERTY() class USlider* Amount;
    UPROPERTY() TArray<class UEditableTextBox*> Names;
    void Line(const FString& Text,int32 Size=17);
    void Option(const FString& Text,const FString& Key,class UPanelWidget* Parent=nullptr);
    FString Selected;
    int32 Target=0,Min=0,Max=0;
    UFUNCTION() void Slide(float Value);
    UPROPERTY() class UTextBlock* PriceLabel;
private:
    UPROPERTY() class ARoomMode* Mode;
};

UCLASS()
class ARoomMode : public AGameModeBase {
    GENERATED_BODY()
public:
    ARoomMode();
    void BeginPlay() override;
    void EndPlay(const EEndPlayReason::Type Reason) override;
    void Tick(float Delta) override;
    void Input(const FString& Key);
    FString Page="Home",Message;
    int32 Players=4,Humans=1,Difficulty=1;
    TSharedPtr<FJsonObject> State;
    bool Busy=false,CloseView=false,RememberOpponents=false;
    TArray<FString> Lines,PlayerNames;
private:
    void Send(const FString& Command);
    void PaintTable();
    void BuildRoom();
    void ClearPieces();
    void Cover();
    void LockFocus();
    void Camera();
    UStaticMeshComponent* Mesh(FString Form,FVector Position,FVector Scale,FLinearColor Color,bool Temporary=false);
    void Caption(FString Text,FVector Position,float Size,FColor Color,bool Flat=false);
    UPROPERTY() URoomPanel* Panel;
    UPROPERTY() AActor* Stage;
    UPROPERTY() class ACameraActor* Eye;
    UPROPERTY() TArray<USceneComponent*> Pieces;
    UPROPERTY() TMap<FString,UStaticMesh*> Shapes;
    UPROPERTY() class UMaterialInterface* Surface;
    UPROPERTY() TMap<FColor,class UMaterialInstanceDynamic*> Palette;
    UPROPERTY() UStaticMeshComponent* TurnHalo;
    TMap<TWeakObjectPtr<USceneComponent>,FVector> Destinations;
    FVector LookAt=FVector(0,0,85);
    int32 Epoch=0,LastBoard=0,LastHand=-1;
    FString LastSession;
    TArray<int32> PreviousWagers;
    int32 LastRevision=-1;
    FTimerHandle BotTimer;
    FDelegateHandle FocusDelegate;
};
